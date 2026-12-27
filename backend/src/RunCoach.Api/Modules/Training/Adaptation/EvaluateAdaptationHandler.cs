using System.Globalization;
using JasperFx.Events;
using Marten;
using Microsoft.Extensions.Logging;
using RunCoach.Api.Infrastructure;
using RunCoach.Api.Infrastructure.Idempotency;
using RunCoach.Api.Modules.Coaching;
using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Conversation;
using RunCoach.Api.Modules.Coaching.Models;
using RunCoach.Api.Modules.Coaching.Models.Structured;
using RunCoach.Api.Modules.Coaching.Onboarding;
using RunCoach.Api.Modules.Coaching.Sanitization;
using RunCoach.Api.Modules.Training.Models;
using RunCoach.Api.Modules.Training.Plan;
using RunCoach.Api.Modules.Training.Plan.Models;
using RunCoach.Api.Modules.Training.Safety;
using RunCoach.Api.Modules.Training.Workouts;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Wolverine command handler for <see cref="EvaluateAdaptationCommand"/>. Orchestrates the deterministic adaptation
/// paths, safety gate, deviation engine, escalation classifier, micro-adjust
/// planner, and emits events ONLY: every side-effect (event appends, the
/// signal-state document, the idempotency marker) stages on the single Marten
/// <see cref="IDocumentSession"/> that Wolverine's transactional middleware
/// commits after the handler returns. The handler runs as a regular Wolverine
/// handler (NOT an <c>[AggregateHandler]</c>) and never touches
/// <c>RunCoachDbContext</c> for writes; its only relational reads are the
/// already-committed log (<see cref="IWorkoutLogRepository.GetByIdAsync"/>) and the
/// runner's time zone (<see cref="ILocalDateProvider"/>).
/// </summary>
/// <remarks>
/// <para>
/// Per-call flow (ladder, L0–L1 deterministic; L2 is the first LLM level):
/// <list type="number">
/// <item>Idempotency check keyed off <c>WorkoutLogId</c>; on hit return the
///   byte-identical prior response, stage nothing.</item>
/// <item>Read the committed log (user-scoped, read-only).</item>
/// <item>Sanitize the log's free-text and run
///   <see cref="ISafetyGate.Classify"/> on the sanitized note + metrics.</item>
/// <item>Off-plan short-circuit: a null prescription snapshot yields a null
///   <see cref="DeviationResult"/>. Append the scripted safety message when the
///   gate raised one, record the no-op response so replays short-circuit, and
///   leave the plan alone.</item>
/// <item>Red short-circuits: append ONLY <see cref="SafetySignalRaised"/> with
///   the scripted content for the matched category, no LLM, no plan change,
///   no signal-state advance.</item>
/// <item>Amber appends the scripted <see cref="AmberReferralContent"/> referral
///   BEFORE the escalation branch, so every outcome below, absorb, nudge,
///   dead-zone hold, restructure, and even a terminal L2 failure, surfaces it
/// deduped per log against the committed stream.</item>
/// <item>Rehydrate <see cref="AdaptationSignalState"/> from its per-plan Marten
///   document (validated via the <see cref="AdaptationSignalStateDocument.ToState"/>
///   factory boundary; <see cref="AdaptationSignalState.Initial"/> when absent),
///   classify, then route: L0 absorb appends nothing (the state document still
///   advances); L1 plans a forward swap via <see cref="MicroAdjustPlanner"/> and
///   appends exactly one <see cref="PlanAdaptedFromLog"/> nudge; an unswappable
///   L1 escalates into the L2 restructure path.</item>
/// <item>L2 Green/Amber restructure: compose the adaptation prompt, make exactly
/// ONE structured-output LLM call (SDK-side retries only), validate via
///   <see cref="PlanAdaptationOutputValidator"/>, compute the deterministic diff via
///   <see cref="RestructureDiffCalculator"/>, reject a measured load increase after a
///   warning via <see cref="RestructureLoadCheck"/>, then append one
///   <see cref="PlanAdaptedFromLog"/> restructure and advance the signal state.</item>
/// <item>The marker records LAST on every committing path so it persists
///   atomically with the appends it memoizes.</item>
/// </list>
/// </para>
/// <para>
/// Failure semantics: nothing is staged on failure paths, with ONE deliberate
/// exception. Any uncaught exception aborts the Wolverine-bracketed Marten
/// transaction, rolling back marker, events, and state document together, so a
/// retried run re-evaluates against fresh state. A <em>caught</em> terminal
/// <see cref="CoachingLlmException"/> (or post-decode reject) on the L2 path is
/// different: the handler returns the <c>Kind=Error</c> envelope normally, so
/// Wolverine COMMITS the session, the L2 path stages no plan event, state
/// document, or marker before the LLM call, validation, and diff have all
/// succeeded, so what commits is the Amber referral alone when the tier is Amber
/// (a safety turn is never dropped because the restructure failed)
/// and an empty transaction otherwise. The marker stays released either way; the
/// retried evaluation re-runs in full and the per-log referral dedupe keeps the
/// committed referral from appending twice.
/// </para>
/// </remarks>
public sealed partial class EvaluateAdaptationHandler
{
    /// <summary>
    /// Retry the handler after a concurrent stream write. A failed transaction rolls back its
    /// marker, so each attempt checks the latest state before appending.
    /// </summary>
    internal const int MaxConcurrencyRetries = 3;

    /// <summary>
    /// User-facing message for the non-retryable envelope when the LLM's proposal
    /// fails post-decode validation (or is not the restructure the deterministic
    /// ladder asked for). Mirrors <see cref="PermanentCoachingLlmException"/>
    /// semantics: retrying the identical request is unlikely to help, the log is
    /// already saved, and no plan change was applied.
    /// </summary>
    private const string RejectedProposalMessage =
        "The coach proposed a plan change that did not pass safety validation, so your "
        + "plan was left unchanged. Your workout log is saved.";

    // The type is a stateless logical handler container: Wolverine codegen
    // emits a non-static handler stub that calls the static `Handle` method,
    // and `ILogger<EvaluateAdaptationHandler>` needs a non-static type argument.
    // The private constructor prevents instantiation in test code.
    private EvaluateAdaptationHandler()
    {
    }

    /// <summary>
    /// Wolverine chain-configuration hook, discovered by convention and applied
    /// once at startup before code generation. Scopes the adaptation-specific
    /// concurrency policy to THIS message type only: an
    /// <see cref="EventStreamUnexpectedMaxEventIdException"/> (two adaptation
    /// evaluations racing appends on the same plan stream under Rich append mode)
    /// retries inline a bounded number of times; on exhaustion the conflict
    /// propagates to the inline caller rather than dead-lettering (inline
    /// <c>InvokeForTenantAsync</c> dispatch never reaches the durable error queue -
    /// verified). Chain rules are evaluated before the globally registered
    /// rules, so the global first-write-wins dead-letter routing keeps
    /// governing the onboarding and regenerate chains untouched.
    /// </summary>
    /// <param name="chain">The handler chain for <see cref="EvaluateAdaptationCommand"/>.</param>
    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        ConfigureFailureRules(chain);
    }

    /// <summary>
    /// Wolverine command handler. Wolverine's <c>AutoApplyTransactions</c> policy
    /// brackets the Marten <c>IDocumentSession</c> with a single transaction-scoped
    /// <c>SaveChangesAsync</c> after the handler returns; the handler itself never
    /// calls <c>SaveChangesAsync</c>.
    /// </summary>
    /// <param name="cmd">The evaluate-adaptation command.</param>
    /// <param name="session">Marten session bracketed by Wolverine's transactional middleware.</param>
    /// <param name="workoutLogs">Read-only access to the committed log (writes prohibited).</param>
    /// <param name="deviationEngine">Deterministic prescribed-vs-actual comparison.</param>
    /// <param name="recentLogSanitizer">Sanitizer for the log's note + metric values.</param>
    /// <param name="safetyGate">Deterministic keyword safety classifier; runs before any LLM.</param>
    /// <param name="escalationClassifier">Deterministic escalation ladder.</param>
    /// <param name="assembler">Context assembler composing the L2 adaptation prompt (sanitized, nonce-spotlighted).</param>
    /// <param name="llm">Coaching LLM adapter, invoked on the L2 restructure path only.</param>
    /// <param name="idempotency">Idempotency store backed by the same <paramref name="session"/>.</param>
    /// <param name="localDate">The runner's own date, read only to measure load after a warning.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The flat response envelope surfaced by the create flow.</returns>
    public static async Task<AdaptationResponseDto> Handle(
        EvaluateAdaptationCommand cmd,
        IDocumentSession session,
        IWorkoutLogRepository workoutLogs,
        IDeviationEngine deviationEngine,
        IRecentLogSanitizer recentLogSanitizer,
        ISafetyGate safetyGate,
        IEscalationClassifier escalationClassifier,
        IContextAssembler assembler,
        ICoachingLlm llm,
        IIdempotencyStore idempotency,
        ILocalDateProvider localDate,
        ILogger<EvaluateAdaptationHandler> logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(workoutLogs);
        ArgumentNullException.ThrowIfNull(deviationEngine);
        ArgumentNullException.ThrowIfNull(recentLogSanitizer);
        ArgumentNullException.ThrowIfNull(safetyGate);
        ArgumentNullException.ThrowIfNull(escalationClassifier);
        ArgumentNullException.ThrowIfNull(assembler);
        ArgumentNullException.ThrowIfNull(llm);
        ArgumentNullException.ThrowIfNull(idempotency);
        ArgumentNullException.ThrowIfNull(localDate);
        ArgumentNullException.ThrowIfNull(logger);

        // (1) idempotency short-circuit: one adaptation evaluation commits per
        //     log, ever. On hit return the byte-identical prior response.
        var prior = await idempotency
            .SeenAsync<AdaptationResponseDto>(cmd.WorkoutLogId, ct)
            .ConfigureAwait(false);
        if (prior is not null)
        {
            LogIdempotentReplay(logger, cmd.WorkoutLogId, cmd.UserId);
            return prior;
        }

        // Read the saved log. If it is missing, throw before staging events or a
        // marker. The handler never updates the log.
        var log = await workoutLogs
            .GetByIdAsync(cmd.UserId, cmd.WorkoutLogId, ct)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"Cannot evaluate adaptation: workout log {cmd.WorkoutLogId} not found for user {cmd.UserId}.");

        // (3) build the triggering log's detail view ONCE, RAW. The safety gate
        // scans a separately-sanitized copy; the raw
        //     detail flows to the L2 assembler, which owns the single sanitization
        //     pass for the prompt and sanitizes raw input by contract (see
        //     IContextAssembler.ComposeForAdaptationAsync + its tests). Sanitizing
        //     here too would double-wrap and triple-escape the note the LLM sees.
        var detail = LoggedWorkoutDetailMapper.ToLoggedWorkoutDetail(log);
        var sanitizedForGate = await recentLogSanitizer.SanitizeAsync(detail, ct).ConfigureAwait(false);
        var safety = safetyGate.Classify(sanitizedForGate.Notes, sanitizedForGate.Metrics);

        // (4) off-plan short-circuit: a null prescription snapshot yields a null
        //     deviation, so there is no plan change and no LLM. The runner still
        //     sees the scripted message when the note raised a warning.
        //     The no-op response IS recorded so a replayed submission
        //     short-circuits at step (1); the marker rides this same transaction.
        var deviation = deviationEngine.Evaluate(log);
        if (deviation is null)
        {
            await AppendOffPlanSafetyMessageAsync(session, cmd, safety, logger, ct).ConfigureAwait(false);
            LogOffPlanNoOp(logger, cmd.WorkoutLogId);
            return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Absorb);
        }

        // A non-null deviation implies an on-plan log per the engine's contract,
        // and the snapshot's `SourcePlanId` carries the server-authoritative
        // plan stream id, no EF profile read is needed to resolve the stream.
        var snapshot = log.Prescription!;
        var planId = snapshot.SourcePlanId;

        // (5) Red short-circuits the whole flow: append ONLY the scripted safety
        //     turn, no LLM, no plan change, no signal-state advance. Safety is
        // never left to LLM self-policing.
        if (safety.Tier == SafetyTier.Red)
        {
            session.Events.Append(planId, BuildSafetySignal(cmd.WorkoutLogId, safety));
            LogRedShortCircuit(logger, cmd.WorkoutLogId, safety.Category);
            return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Absorb);
        }

        // Stage the referral before escalation. The transaction can commit
        // a referral even if the proposal fails. Check the log ID on retry
        // so the runner sees the referral only once.
        await AppendAmberReferralIfRequiredAsync(session, planId, cmd.WorkoutLogId, safety, logger, ct)
            .ConfigureAwait(false);

        // The runner can replace the plan while the review waits. Leave the old plan alone, and
        // spare the model call. ReviewWorkoutHandler copies a safety message to the current plan.
        var profile = await session.LoadAsync<OnboardingView>(cmd.UserId, ct).ConfigureAwait(false);
        if (profile?.CurrentPlanId is { } currentPlanId && currentPlanId != planId)
        {
            LogReplacedPlanNoOp(logger, cmd.WorkoutLogId, planId);
            return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Absorb);
        }

        // (6) rehydrate the prior signal state through the validating factory
        //     boundary; a plan with no adaptation history starts from Initial.
        var stateDocument = await session
            .LoadAsync<AdaptationSignalStateDocument>(planId, ct)
            .ConfigureAwait(false);
        var priorState = stateDocument?.ToState() ?? AdaptationSignalState.Initial;

        // (7) deterministic escalation.
        var decision = escalationClassifier.Classify(deviation, safety.Tier, priorState);

        // (8) L0 absorb: an absorb never produces an event, but the signal-state
        //     document still advances so accumulated minor deviations can cross
        //     a threshold on a later log.
        if (decision.EscalationLevel == EscalationLevel.Absorb)
        {
            session.Store(AdaptationSignalStateDocument.From(planId, decision.NextState));
            return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Absorb);
        }

        // (9) L1 micro-adjust: swap the missed key workout forward within the
        //     live micro week, deterministic, no LLM. No live micro detail for
        //     the prescribed week, or no valid non-stacking forward swap,
        //     escalates L1 -> L2.
        // Both the L1 swap and the L2 prompt composition read the live plan
        // projection; load it once for whichever branch follows.
        var plan = await session.LoadAsync<PlanProjectionDto>(planId, ct).ConfigureAwait(false);

        if (decision.EscalationLevel == EscalationLevel.MicroAdjust)
        {
            // A micro-adjust reschedules an ACTUAL missed key workout forward. The
            // classifier also fires L1 on accumulated under-performance (the rolling
            // score reaching the micro-adjust threshold), but a score-driven L1 can
            // ride a COMPLETED log: there is no missed session to move, and swapping
            // the prescribed day would emit a false "you missed it" nudge against a
            // workout the runner finished. Gate the swap on the real miss; absorb the
            // score-driven case deterministically so the rolling score keeps climbing
            // toward the L2 threshold rather than over-escalating a
            // sub-restructure-threshold signal into an LLM restructure (the
            // restructure is reserved for the threshold crossing).
            if (deviation.CompletionStatus == CompletionStatus.Skipped && deviation.IsKeyWorkout)
            {
                var currentWeek = LiveMicroWeek(plan, snapshot.WeekNumber);
                if (currentWeek is not null
                    && MicroAdjustPlanner.TryPlanSwap(currentWeek, snapshot.DayOfWeek, snapshot.WeekNumber, out var diff))
                {
                    session.Events.Append(
                        planId,
                        new PlanAdaptedFromLog(
                            cmd.WorkoutLogId,
                            AdaptationKind.Nudge,
                            EscalationLevel.MicroAdjust,
                            safety.Tier,
                            BuildNudgeRationale(diff),
                            diff));
                    session.Store(AdaptationSignalStateDocument.From(planId, decision.NextState));
                    LogNudgeApplied(logger, cmd.WorkoutLogId, planId, snapshot.WeekNumber);
                    return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Nudge);
                }

                // A missed key workout with no valid forward swap escalates L1 -> L2.
                LogMicroAdjustEscalated(logger, cmd.WorkoutLogId, planId, snapshot.WeekNumber);
            }
            else
            {
                // Score-driven L1: no missed session to reschedule. Advance the
                // signal-state document and absorb without an event, the score
                // carries forward so a later log crosses cleanly into the L2
                // restructure rather than this 2.0-score signal jumping the ladder.
                session.Store(AdaptationSignalStateDocument.From(planId, decision.NextState));
                LogScoreDrivenMicroAdjustAbsorbed(logger, cmd.WorkoutLogId, planId, snapshot.WeekNumber);
                return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Absorb);
            }
        }

        // (10) L2 restructure: the first level that invokes the coaching LLM.
        return await RestructureAsync(
            cmd,
            planId,
            plan,
            snapshot,
            deviation,
            detail,
            decision,
            safety,
            session,
            assembler,
            llm,
            idempotency,
            localDate,
            logger,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Registers the bounded-retry-then-dead-letter rule for stream-version
    /// conflicts. Extracted from <see cref="Configure"/> so unit tests can
    /// exercise the registration against a substitutable policy surface
    /// (constructing a real <c>HandlerChain</c> requires Wolverine's internal
    /// handler graph).
    /// </summary>
    /// <remarks>
    /// The rule targets <see cref="EventStreamUnexpectedMaxEventIdException"/>
    /// because that is the exception a lost Rich-append-mode race on an EXISTING
    /// plan stream actually surfaces as: the loser's commit violates the events
    /// table's (stream id, version) uniqueness and Marten transforms that Postgres
    /// error into this type (a <see cref="JasperFx.ConcurrencyException"/>
    /// subclass). <c>Marten.Exceptions.ConcurrentUpdateException</c> deliberately
    /// does NOT appear here: it sits outside the <c>JasperFx.ConcurrencyException</c>
    /// hierarchy and is raised for session-level write collisions, not for this
    /// append conflict, a rule keyed on it never fires for the adaptation race.
    /// </remarks>
    /// <param name="policies">The failure-policy surface to register on.</param>
    internal static void ConfigureFailureRules(IWithFailurePolicies policies)
    {
        ArgumentNullException.ThrowIfNull(policies);

        // RetryTimes then MoveToErrorQueue: the terminal dead-letter step is inert
        // while this command is dispatched inline (InvokeForTenantAsync applies
        // Retry rules but never dead-letters, verified), so an exhausted
        // retry propagates to the caller instead. The MoveToErrorQueue terminal
        // is retained only for the day this command moves onto a durable pipeline.
        policies.OnException<EventStreamUnexpectedMaxEventIdException>()
            .RetryTimes(MaxConcurrencyRetries)
            .Then.MoveToErrorQueue();
    }

    /// <summary>
    /// Finds the safety message that an earlier evaluation of this log committed to a plan. A failed
    /// model call keeps the referral but releases the idempotency marker, so the retried evaluation
    /// must not append a second one. Events staged on this session are not visible here, which is
    /// fine because the handler appends at most one per run. A plan stream stays short, so a full
    /// fetch is cheap. The null check covers substituted sessions in unit tests.
    /// </summary>
    /// <param name="session">Tenant session.</param>
    /// <param name="planId">The plan stream to search.</param>
    /// <param name="workoutLogId">The log that raised the message.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The committed message, or null.</returns>
    internal static async Task<SafetySignalRaised?> FindSafetySignalAsync(
        IDocumentSession session,
        Guid planId,
        Guid workoutLogId,
        CancellationToken ct)
    {
        var events = await session.Events.FetchStreamAsync(planId, token: ct).ConfigureAwait(false);
        return events?
            .Select(e => e.Data)
            .OfType<SafetySignalRaised>()
            .FirstOrDefault(signal => signal.TriggeringWorkoutLogId == workoutLogId);
    }

    /// <summary>
    /// The L2 LLM restructure path:
    /// compose the adaptation prompt, make exactly ONE structured-output call
    /// against the byte-stable <see cref="AdaptationSchema.Frozen"/> schema
    /// with retries handled by the SDK, validate via <see cref="PlanAdaptationOutputValidator"/>,
    /// compute the deterministic diff via <see cref="RestructureDiffCalculator"/>,
    /// and only then stage the event + state + marker.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Wolverine commits the session on a handled error. Delay staging plan
    /// changes until generation, validation and diff calculation succeed.
    /// On failure the marker stays unset, so the runner can retry.
    /// </para>
    /// <para>
    /// The caller stages the Amber referral before the model call. A handled
    /// failure can commit that referral without changing the plan.
    /// </para>
    /// </remarks>
    private static async Task<AdaptationResponseDto> RestructureAsync(
        EvaluateAdaptationCommand cmd,
        Guid planId,
        PlanProjectionDto? plan,
        WorkoutPrescriptionSnapshot snapshot,
        DeviationResult deviation,
        LoggedWorkoutDetail detail,
        EscalationDecision decision,
        SafetyClassification safety,
        IDocumentSession session,
        IContextAssembler assembler,
        ICoachingLlm llm,
        IIdempotencyStore idempotency,
        ILocalDateProvider localDate,
        ILogger logger,
        CancellationToken ct)
    {
        // An on-plan log whose plan stream has no materialized projection is a
        // protocol violation; throwing aborts the transaction with nothing staged.
        if (plan is null)
        {
            throw new InvalidOperationException(
                $"Cannot restructure: no plan projection found for plan {planId}.");
        }

        // Echo-back renders the EXECUTED level: this path always runs a restructure
        // (a direct L2 OR an escalated unswappable L1), so the prompt, the appended
        // event, and the validator policy all agree on EscalationLevel.Restructure -
        // never the classifier's pre-escalation MicroAdjust level, which would render
        // a contradictory "Escalation level: MicroAdjust" while the validator hard-
        // requires a Restructure proposal.
        var composition = await assembler
            .ComposeForAdaptationAsync(plan, EscalationLevel.Restructure, safety.Tier, deviation, detail, ct)
            .ConfigureAwait(false);

        // Let the SDK retry. Catch terminal model failures here. Other exceptions,
        // including cancellation, must abort the transaction.
        PlanAdaptationOutput output;
        AnthropicUsage usage;
        try
        {
            (output, usage) = await llm
                .GenerateStructuredAsync<PlanAdaptationOutput>(
                    composition.SystemPrompt,
                    composition.UserMessage,
                    AdaptationSchema.Frozen,
                    CacheControl.Ephemeral1h,
                    ct)
                .ConfigureAwait(false);
        }
        catch (CoachingLlmException ex)
        {
            LogAdaptationLlmFailed(logger, cmd.WorkoutLogId, planId, ex);
            return AdaptationResponseDto.FromError(ex);
        }

        // Post-decode policy (handler-owned): a structurally/safety-invalid
        // proposal, or a proposal that contradicts the deterministic ladder by
        // not being a restructure (the deterministic layer decides the
        // level; the LLM never absorbs a sustained deviation away), maps to a
        // non-retryable Kind=Error envelope with no restructure staged (an
        // Amber referral, if any, persists). The reject is
        // terminal: there is exactly one structured-output call and no corrective
        // prompt after the validator rejects a proposal.
        var validation = PlanAdaptationOutputValidator.Validate(output);
        if (!validation.IsValid || output.AdaptationKind != AdaptationKind.Restructure)
        {
            LogRestructureProposalRejected(
                logger, cmd.WorkoutLogId, planId, validation.Violation, output.AdaptationKind);
            return AdaptationResponseDto.FromError(
                new PermanentCoachingLlmException(RejectedProposalMessage, null));
        }

        // Echo integrity for GATE-BEFORE-INCREASE: the validator above clamps a load
        // increase against output.SafetyTier, the tier the LLM echoed back, but the
        // deterministic gate (safety.Tier) is the authoritative classification. The
        // prompt instructs verbatim echo-back; instruction is not enforcement. A
        // mismatch means the clamp evaluated against a tier the gate never assigned
        // (e.g. an echoed Green over an Amber gate would let a positive NetLoadDelta
        // through), so reject it here, the invariant must never depend on the LLM
        // policing its own tier. No restructure staged (the Amber referral,
        // if any, persists).
        if (output.SafetyTier != safety.Tier)
        {
            LogRestructureTierEchoMismatch(logger, cmd.WorkoutLogId, planId, safety.Tier, output.SafetyTier);
            return AdaptationResponseDto.FromError(
                new PermanentCoachingLlmException(RejectedProposalMessage, null));
        }

        // Internal-consistency gate: when the restructure revises the
        // current week's weekly target, that target must equal the total distance of
        // the week's RESULTING workouts, the sparse revisions applied over the days
        // left untouched. Consider a target that matched only the edited
        // workouts while an untouched workout pushed the real week higher; that
        // contradiction is terminal, the projection-aware companion to the
        // pure validator above. No restructure staged (the Amber referral, if
        // any, persists), so this gate sits before any append below.
        var consistency = RestructureConsistencyCheck.Evaluate(
            output.RestructurePlan!, plan, snapshot.WeekNumber);
        if (!consistency.IsConsistent)
        {
            LogRestructureWeeklyTargetInconsistent(
                logger,
                cmd.WorkoutLogId,
                planId,
                snapshot.WeekNumber,
                consistency.ProposedWeeklyTargetKm,
                consistency.ResultingWorkoutSumKm);
            return AdaptationResponseDto.FromError(
                new PermanentCoachingLlmException(RejectedProposalMessage, null));
        }

        // The diff is structured data computed deterministically from
        // the validated proposal against the projection, never parsed prose.
        var diff = RestructureDiffCalculator.Calculate(output.RestructurePlan!, plan, snapshot.WeekNumber);

        // GATE-BEFORE-INCREASE on the real change. The validator only sees the load change
        // the model declares, so measure the workouts and targets that would be saved.
        if (safety.Tier != SafetyTier.Green
            && RestructureLoadCheck.FindIncrease(
                diff,
                snapshot.WeekNumber,
                FirstDayAhead(plan, snapshot, await localDate.GetTodayAsync(cmd.UserId, ct).ConfigureAwait(false)),
                plan.MicroWorkoutsByWeek.ContainsKey(snapshot.WeekNumber)) is { } increase)
        {
            LogRestructureLoadIncreaseRejected(
                logger,
                cmd.WorkoutLogId,
                planId,
                safety.Tier,
                increase.WeekNumber,
                increase.Measure,
                increase.IncreaseKm,
                output.NetLoadDelta);
            return AdaptationResponseDto.FromError(
                new PermanentCoachingLlmException(RejectedProposalMessage, null));
        }

        // Staging begins only now that LLM + validate + diff have all succeeded.
        session.Events.Append(
            planId,
            new PlanAdaptedFromLog(
                cmd.WorkoutLogId,
                AdaptationKind.Restructure,
                EscalationLevel.Restructure,
                safety.Tier,
                output.Rationale,
                diff));

        // Save the executed action. If a swap escalates to a restructure, retaining the
        // original state would bypass the cooldown on the next log. Both paths must record
        // the adjustment date.
        var restructuredState = AdaptationSignalState.Create(
            PlanState.NeedsAdjustment,
            decision.NextState.RollingDeviationScore,
            decision.NextState.ConsecutiveMissedDays,
            deviation.OccurredOn);
        session.Store(AdaptationSignalStateDocument.From(planId, restructuredState));
        LogRestructureApplied(
            logger,
            cmd.WorkoutLogId,
            planId,
            usage.InputTokens,
            usage.OutputTokens,
            usage.CacheCreationInputTokens,
            usage.CacheReadInputTokens);
        return RecordAndReturn(idempotency, cmd.WorkoutLogId, AdaptationKind.Restructure);
    }

    /// <summary>
    /// Records the resolved <c>Kind=Adapted</c> response for the given plan-change
    /// kind and returns it, the shared tail of EVERY committing path: the
    /// deterministic absorb/nudge paths AND the LLM restructure path
    /// (<see cref="RestructureAsync"/> calls it with
    /// <see cref="AdaptationKind.Restructure"/>). The marker is always the LAST
    /// thing staged so it commits atomically with whatever the path appended before
    /// it, memoizing the exact envelope a replay must return.
    /// </summary>
    private static AdaptationResponseDto RecordAndReturn(
        IIdempotencyStore idempotency,
        Guid workoutLogId,
        AdaptationKind kind)
    {
        var response = AdaptationResponseDto.Adapted(kind);
        idempotency.Record(workoutLogId, response);
        return response;
    }

    /// <summary>
    /// Stages the scripted per-category Amber referral when
    /// the gate classified Amber and no prior evaluation of this log already
    /// committed one. Extracted from <see cref="Handle"/> so the single safety
    /// append lives outside the escalation control flow; the per-log
    /// <see cref="FindSafetySignalAsync"/> check keeps a marker-released retry
    /// (after a committed terminal-L2 failure) from double-appending. The scripted
    /// per-category route, mirroring the Red-tier <see cref="CrisisResponseContent"/>
    /// / <see cref="EmergencyResponseContent"/> routing, is chosen deliberately over
    /// LLM prose so the safety turn stays deterministic.
    /// </summary>
    private static async Task AppendAmberReferralIfRequiredAsync(
        IDocumentSession session,
        Guid planId,
        Guid workoutLogId,
        SafetyClassification safety,
        ILogger logger,
        CancellationToken ct)
    {
        if (safety.Tier != SafetyTier.Amber
            || await FindSafetySignalAsync(session, planId, workoutLogId, ct).ConfigureAwait(false) is not null)
        {
            return;
        }

        session.Events.Append(planId, BuildSafetySignal(workoutLogId, safety));
        LogAmberReferralAppended(logger, workoutLogId, planId, safety.Category);
    }

    /// <summary>
    /// Stages the scripted safety message for a run that is not on the plan. It goes to the current
    /// plan, where the conversation looks for it. A runner without a plan gets the same words in
    /// their own chat history. The marker commits with the message, so a retry cannot repeat it.
    /// </summary>
    private static async Task AppendOffPlanSafetyMessageAsync(
        IDocumentSession session,
        EvaluateAdaptationCommand cmd,
        SafetyClassification safety,
        ILogger logger,
        CancellationToken ct)
    {
        if (safety.Tier == SafetyTier.Green)
        {
            return;
        }

        var signal = BuildSafetySignal(cmd.WorkoutLogId, safety);
        var profile = await session.LoadAsync<OnboardingView>(cmd.UserId, ct).ConfigureAwait(false);
        if (profile?.CurrentPlanId is { } currentPlanId)
        {
            session.Events.Append(currentPlanId, signal);
        }
        else
        {
            await session
                .StartStreamOrAppendAsync<ConversationView>(
                    cmd.UserId,
                    new CoachMessagePosted(
                        cmd.UserId,
                        ConversationTurnId.DeriveSafetyTurnId(cmd.WorkoutLogId),
                        signal.Content,
                        IsErrored: false,
                        LoggedRun: null),
                    ct)
                .ConfigureAwait(false);
        }

        LogOffPlanSafetyMessage(logger, cmd.WorkoutLogId, safety.Tier, safety.Category);
    }

    /// <summary>Builds the safety event with the scripted words for its tier and category.</summary>
    private static SafetySignalRaised BuildSafetySignal(Guid workoutLogId, SafetyClassification safety)
    {
        var content = (safety.Tier, safety.Category) switch
        {
            (SafetyTier.Red, ReferralCategory.Crisis) => CrisisResponseContent.CrisisResponse,
            (SafetyTier.Red, _) => EmergencyResponseContent.EmergencyResponse,
            (_, ReferralCategory.Injury) => AmberReferralContent.InjuryReferral,
            _ => AmberReferralContent.RedSReferral,
        };
        return new SafetySignalRaised(workoutLogId, safety.Tier, safety.Category, content);
    }

    /// <summary>
    /// The first day of the logged run's week that is still ahead: the day after the run, or today
    /// when the run was logged late. Above 6 when that week is over.
    /// </summary>
    private static int FirstDayAhead(PlanProjectionDto plan, WorkoutPrescriptionSnapshot snapshot, DateOnly today)
    {
        var daysSincePlanStart = today.DayNumber - plan.PlanStartDate.DayNumber;
        return Math.Max(snapshot.DayOfWeek + 1, daysSincePlanStart - ((snapshot.WeekNumber - 1) * 7));
    }

    /// <summary>
    /// Read the requested week from the loaded plan. A missing view or a week
    /// without detailed workouts returns null. The caller escalates because it
    /// cannot choose a valid swap without the schedule.
    /// </summary>
    private static WorkoutOutput[]? LiveMicroWeek(PlanProjectionDto? plan, int weekNumber) =>
        plan is not null && plan.MicroWorkoutsByWeek.TryGetValue(weekNumber, out var micro)
            ? micro.Workouts
            : null;

    /// <summary>
    /// Renders the deterministic, user-facing one-liner for a nudge from the
    /// structured diff, never LLM-authored, never parsed back. The diff a
    /// successful <see cref="MicroAdjustPlanner.TryPlanSwap"/> emits always
    /// carries exactly two workout changes: the missed key day and the later
    /// easy day it swapped with.
    /// </summary>
    private static string BuildNudgeRationale(PlanAdaptationDiff diff)
    {
        // A successful TryPlanSwap diff always carries the swapped pair with
        // both Before slots populated: [0] the missed key day, [1] the later
        // easy day. Every interpolated value is already a plain string, so the
        // concatenation is culture-free.
        var keyChange = diff.WorkoutChanges[0];
        var easyChange = diff.WorkoutChanges[1];
        return $"You missed {keyChange.Before!.Title} on {DayName(keyChange.DayOfWeek)}, so I moved it "
            + $"forward to {DayName(easyChange.DayOfWeek)} and slotted {easyChange.Before!.Title} into "
            + $"{DayName(keyChange.DayOfWeek)} instead. The week keeps its quality work without "
            + "stacking hard days back to back.";
    }

    private static string DayName(int dayOfWeek) =>
        CultureInfo.InvariantCulture.DateTimeFormat.GetDayName((DayOfWeek)dayOfWeek);

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Adaptation evaluation idempotent replay workoutLogId={WorkoutLogId} user={UserId}")]
    private static partial void LogIdempotentReplay(ILogger logger, Guid workoutLogId, Guid userId);

    [LoggerMessage(
        EventId = 13,
        Level = LogLevel.Information,
        Message = "Adaptation evaluation left a replaced plan unchanged workoutLogId={WorkoutLogId} planId={PlanId}")]
    private static partial void LogReplacedPlanNoOp(ILogger logger, Guid workoutLogId, Guid planId);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Debug,
        Message = "Adaptation evaluation no-op for off-plan log workoutLogId={WorkoutLogId}")]
    private static partial void LogOffPlanNoOp(ILogger logger, Guid workoutLogId);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Safety gate Red short-circuit workoutLogId={WorkoutLogId} category={Category}: scripted turn appended, no LLM, no plan change")]
    private static partial void LogRedShortCircuit(ILogger logger, Guid workoutLogId, ReferralCategory category);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Information,
        Message = "Deterministic nudge applied workoutLogId={WorkoutLogId} planId={PlanId} week={WeekNumber}")]
    private static partial void LogNudgeApplied(ILogger logger, Guid workoutLogId, Guid planId, int weekNumber);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Information,
        Message = "Micro-adjust not plannable workoutLogId={WorkoutLogId} planId={PlanId} week={WeekNumber}: escalating L1 -> L2")]
    private static partial void LogMicroAdjustEscalated(ILogger logger, Guid workoutLogId, Guid planId, int weekNumber);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Information,
        Message = "LLM restructure applied workoutLogId={WorkoutLogId} planId={PlanId} inputTokens={InputTokens} outputTokens={OutputTokens} cacheCreationInputTokens={CacheCreationInputTokens} cacheReadInputTokens={CacheReadInputTokens}")]
    private static partial void LogRestructureApplied(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        long inputTokens,
        long outputTokens,
        long cacheCreationInputTokens,
        long cacheReadInputTokens);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Warning,
        Message = "Adaptation LLM call failed terminally workoutLogId={WorkoutLogId} planId={PlanId}; returning the Kind=Error envelope with no restructure staged (any step-5b Amber referral persists)")]
    private static partial void LogAdaptationLlmFailed(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        Exception ex);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "Adaptation LLM proposal rejected workoutLogId={WorkoutLogId} planId={PlanId} violation={Violation} proposedKind={ProposedKind}; returning the Kind=Error envelope with no restructure staged (any step-5b Amber referral persists)")]
    private static partial void LogRestructureProposalRejected(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        PlanAdaptationOutputValidationViolation violation,
        AdaptationKind proposedKind);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Information,
        Message = "Score-driven micro-adjust absorbed workoutLogId={WorkoutLogId} planId={PlanId} week={WeekNumber}: no missed key workout to reschedule, signal state advanced toward the L2 threshold")]
    private static partial void LogScoreDrivenMicroAdjustAbsorbed(
        ILogger logger, Guid workoutLogId, Guid planId, int weekNumber);

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Warning,
        Message = "Adaptation LLM safety-tier echo mismatch workoutLogId={WorkoutLogId} planId={PlanId} gateTier={GateTier} echoedTier={EchoedTier}; rejecting the proposal with no restructure staged (any step-5b Amber referral persists)")]
    private static partial void LogRestructureTierEchoMismatch(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        SafetyTier gateTier,
        SafetyTier echoedTier);

    [LoggerMessage(
        EventId = 11,
        Level = LogLevel.Information,
        Message = "Amber referral appended workoutLogId={WorkoutLogId} planId={PlanId} category={Category}: scripted referral staged independent of the escalation outcome")]
    private static partial void LogAmberReferralAppended(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        ReferralCategory category);

    [LoggerMessage(
        EventId = 12,
        Level = LogLevel.Warning,
        Message = "Adaptation LLM restructure internally inconsistent workoutLogId={WorkoutLogId} planId={PlanId} week={WeekNumber}: proposed current-week target {ProposedWeeklyTargetKm} km != resulting workout sum {ResultingWorkoutSumKm} km; rejecting the proposal with no restructure staged (any step-5b Amber referral persists)")]
    private static partial void LogRestructureWeeklyTargetInconsistent(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        int weekNumber,
        int? proposedWeeklyTargetKm,
        int? resultingWorkoutSumKm);

    [LoggerMessage(
        EventId = 14,
        Level = LogLevel.Warning,
        Message = "Adaptation LLM restructure raises load after a warning workoutLogId={WorkoutLogId} planId={PlanId} gateTier={GateTier} week={WeekNumber}: {Measure} rises by {IncreaseKm} km, declared change {DeclaredKm} km; rejecting the proposal with no restructure staged (the referral persists)")]
    private static partial void LogRestructureLoadIncreaseRejected(
        ILogger logger,
        Guid workoutLogId,
        Guid planId,
        SafetyTier gateTier,
        int weekNumber,
        string measure,
        int increaseKm,
        int declaredKm);

    [LoggerMessage(
        EventId = 15,
        Level = LogLevel.Warning,
        Message = "Safety message appended for off-plan log workoutLogId={WorkoutLogId} tier={Tier} category={Category}: no LLM, no plan change")]
    private static partial void LogOffPlanSafetyMessage(
        ILogger logger,
        Guid workoutLogId,
        SafetyTier tier,
        ReferralCategory category);
}
