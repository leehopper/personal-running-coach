using Marten;
using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Conversation;
using RunCoach.Api.Modules.Coaching.Onboarding;
using RunCoach.Api.Modules.Training.Plan.Models;
using RunCoach.Api.Modules.Training.Workouts;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Runs the plan review for a saved workout, posts the chat reply when there is one, then records
/// how the review ended. The result is stored last, so a runner who sees it can also load the
/// plan change and the reply. Each step is safe to repeat when Wolverine redelivers the message.
/// </summary>
public sealed partial class ReviewWorkoutHandler
{
    /// <summary>Attempts before an unexpected fault is recorded as a failed review.</summary>
    internal const int MaxAttempts = 3;

    /// <summary>Limit for the evaluation. Reaching it ends the review as failed, with no retry.</summary>
    internal static readonly TimeSpan EvaluationTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Wolverine's limit for one attempt. Its 60 second default is shorter than one model call.
    /// It stays above the evaluation and reply limits, because nothing can be saved once it cancels the handler.
    /// </summary>
    private const int ExecutionTimeoutSeconds = 20 * 60;

    /// <summary>Limit for writing and saving the chat reply.</summary>
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMinutes(5);

    // Wolverine needs a non-static type for the generated handler and the logger category.
    private ReviewWorkoutHandler()
    {
    }

    /// <summary>Wolverine hook that sets the timeout and retries for this message only.</summary>
    /// <param name="chain">The handler chain for <see cref="ReviewWorkout"/>.</param>
    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);

        chain.ExecutionTimeoutInSeconds = ExecutionTimeoutSeconds;

        // One delay between each pair of attempts, so the number of delays is MaxAttempts - 1.
        chain.OnException<Exception>()
            .RetryWithCooldown(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
    }

    /// <summary>Reviews the workout and stages the result on the handler's session.</summary>
    /// <param name="message">The workout to review.</param>
    /// <param name="envelope">The delivery, read for its attempt number.</param>
    /// <param name="session">Tenant session that Wolverine commits after the handler returns.</param>
    /// <param name="dispatcher">Runs the adaptation in its own transaction.</param>
    /// <param name="workoutLogs">Reads which plan the run was logged against.</param>
    /// <param name="acknowledger">Posts the chat reply for a run confirmed in chat.</param>
    /// <param name="timeProvider">Clock for the result's timestamp.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="ct">Cancelled on shutdown or timeout.</param>
    /// <returns>A task that completes when the result is staged.</returns>
    public static async Task Handle(
        ReviewWorkout message,
        Envelope envelope,
        IDocumentSession session,
        IAdaptationEvaluationDispatcher dispatcher,
        IWorkoutLogRepository workoutLogs,
        IConfirmedLogAcknowledger acknowledger,
        TimeProvider timeProvider,
        ILogger<ReviewWorkoutHandler> logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(workoutLogs);
        ArgumentNullException.ThrowIfNull(acknowledger);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        // A double save or a redelivery can queue the same review twice. Stop before a second model
        // call when the review has finished, or when it failed after this message was queued.
        var previous = await session
            .LoadAsync<WorkoutReviewDocument>(message.WorkoutLogId, ct)
            .ConfigureAwait(false);
        if (previous is { Status: WorkoutReviewStatus.Reviewed } || previous?.CompletedAt >= message.RequestedAt)
        {
            return;
        }

        var isLastAttempt = envelope.Attempts >= MaxAttempts;
        using var evaluationLimit = new CancellationTokenSource(EvaluationTimeout, timeProvider);
        using var evaluation = CancellationTokenSource.CreateLinkedTokenSource(ct, evaluationLimit.Token);

        AdaptationResponseDto outcome;
        try
        {
            outcome = await dispatcher
                .EvaluateAsync(message.WorkoutLogId, message.UserId, evaluation.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (
            (isLastAttempt || evaluationLimit.IsCancellationRequested) && !ct.IsCancellationRequested)
        {
            // Earlier attempts rethrow and are retried. A shutdown also rethrows, so the stored
            // message runs again after the restart.
            LogReviewFailed(logger, message.WorkoutLogId, ex);
            outcome = new AdaptationResponseDto { Kind = AdaptationResponseKind.Error };
        }

        await CarryOverSafetyMessageAsync(message, session, workoutLogs, ct).ConfigureAwait(false);

        // Reply after the evaluation commits, so the reply never comes before its safety message.
        if (message.Reply is { } reply)
        {
            using var replyLimit = new CancellationTokenSource(ReplyTimeout, timeProvider);
            using var replying = CancellationTokenSource.CreateLinkedTokenSource(ct, replyLimit.Token);
            try
            {
                await acknowledger
                    .AcknowledgeAsync(message.UserId, message.WorkoutLogId, reply, outcome, replying.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (isLastAttempt && !ct.IsCancellationRequested)
            {
                // Earlier attempts rethrow. The retry reads the finished evaluation from its marker.
                // The review itself ended, so its result is still stored.
                LogReplyFailed(logger, message.WorkoutLogId, ex);
            }
        }

        session.Store(WorkoutReviewDocument.From(message.WorkoutLogId, outcome, timeProvider.GetUtcNow()));
    }

    /// <summary>
    /// Copies the run's safety message to the current plan when the runner replaced the plan
    /// before or during the review. The conversation shows only the current plan's messages.
    /// </summary>
    private static async Task CarryOverSafetyMessageAsync(
        ReviewWorkout message,
        IDocumentSession session,
        IWorkoutLogRepository workoutLogs,
        CancellationToken ct)
    {
        var log = await workoutLogs.GetByIdAsync(message.UserId, message.WorkoutLogId, ct).ConfigureAwait(false);
        var profile = await session.LoadAsync<OnboardingView>(message.UserId, ct).ConfigureAwait(false);
        if (log is null || profile?.CurrentPlanId is not { } currentPlanId)
        {
            return;
        }

        // A run that is not on the plan has no plan of its own. Its message went to the plan that was
        // current then, which is the previous one if the runner has replaced it since.
        var reviewedPlan = log.Prescription is { } prescription
            ? prescription.SourcePlanId
            : (await session.LoadAsync<PlanProjectionDto>(currentPlanId, ct).ConfigureAwait(false))?.PreviousPlanId;
        if (reviewedPlan is not { } reviewedPlanId || reviewedPlanId == currentPlanId)
        {
            return;
        }

        var signal = await EvaluateAdaptationHandler
            .FindSafetySignalAsync(session, reviewedPlanId, message.WorkoutLogId, ct)
            .ConfigureAwait(false);
        if (signal is null)
        {
            return;
        }

        // A failed review can be requested again, so check for an earlier copy.
        var copied = await EvaluateAdaptationHandler
            .FindSafetySignalAsync(session, currentPlanId, message.WorkoutLogId, ct)
            .ConfigureAwait(false);
        if (copied is null)
        {
            session.Events.Append(currentPlanId, signal);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "The chat reply failed after its last attempt for workout log {WorkoutLogId}; the review result is unaffected.")]
    private static partial void LogReplyFailed(ILogger logger, Guid workoutLogId, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Plan review failed after its last attempt for workout log {WorkoutLogId}; the saved log is unaffected.")]
    private static partial void LogReviewFailed(ILogger logger, Guid workoutLogId, Exception exception);
}
