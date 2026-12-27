using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RunCoach.Api.Modules.Coaching;
using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Conversation;
using RunCoach.Api.Modules.Coaching.Models;
using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;
using Wolverine;

namespace RunCoach.Api.Tests.Modules.Coaching.Conversation;

/// <summary>
/// Unit tests for <see cref="ConfirmedLogAcknowledger"/>: the reply posted after the review of a
/// run confirmed in chat. The full path lives in the integration suite.
/// </summary>
public sealed class ConfirmedLogAcknowledgerTests
{
    private static readonly Guid UserId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ClientMessageId = new("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid WorkoutLogId = new("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public async Task AcknowledgeAsync_AdaptedOutcome_GeneratesAndPersistsTheLlmAck()
    {
        // Arrange
        var (sut, deps) = CreateSut(AdaptationResponseDto.Adapted(AdaptationKind.Nudge));
        deps.ContextAssembler
            .ComposeForAckAsync(Arg.Any<StructuredLogDraft>(), AdaptationKind.Nudge, Arg.Any<CancellationToken>())
            .Returns(new AckPromptComposition("sys", "usr", []));
        deps.Llm.GenerateAsync("sys", "usr", Arg.Any<CancellationToken>())
            .Returns("Logged your 5K. Eased the next day or two — check your plan.");

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert. The LLM-authored ack persists as a non-errored coach turn keyed to the client id
        // (record equality matches the full command).
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                "Logged your 5K. Eased the next day or two — check your plan.",
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, 5.0, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Complete)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_ErrorOutcome_PersistsScriptedAck_WithoutCallingTheLlm()
    {
        // Arrange. A terminal review failure (or lost race) rode back as Kind=Error. The review
        // already failed, so the ack must NOT call the LLM again; it surfaces a scripted message.
        var (sut, deps) = CreateSut(new AdaptationResponseDto
        {
            Kind = AdaptationResponseKind.Error,
            ErrorMessage = "The coach is briefly unavailable.",
            Retryable = true,
        });

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert
        await deps.ContextAssembler.DidNotReceive().ComposeForAckAsync(
            Arg.Any<StructuredLogDraft>(), Arg.Any<AdaptationKind>(), Arg.Any<CancellationToken>());
        await deps.Llm.DidNotReceive().GenerateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                ConversationAckScripts.SavedReviewRetrying,
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, 5.0, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Complete)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_AckLlmFailure_FallsBackToScriptedAck()
    {
        // Arrange. The plan already changed; only writing the reply fails.
        var (sut, deps) = CreateSut(AdaptationResponseDto.Adapted(AdaptationKind.Restructure));
        deps.ContextAssembler
            .ComposeForAckAsync(Arg.Any<StructuredLogDraft>(), Arg.Any<AdaptationKind>(), Arg.Any<CancellationToken>())
            .Returns(new AckPromptComposition("sys", "usr", []));
        deps.Llm.GenerateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<string>>(_ => throw new PermanentCoachingLlmException("ack generation failed", null));

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                ConversationAckScripts.AckUnavailable,
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, 5.0, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Complete)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_AckPersistenceFails_DoesNotThrow()
    {
        // Arrange. A failed append must not fail the review that already committed.
        var (sut, deps) = CreateSut();
        deps.Bus.InvokeForTenantAsync<ConversationTurnPostedResponse>(
                Arg.Any<string>(), Arg.Any<object>(), Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>())
            .Returns<Task<ConversationTurnPostedResponse>>(_ => throw new InvalidOperationException("transient append failure"));

        // Act
        var act = () => sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task AcknowledgeAsync_ShutdownDuringAck_Propagates_SoTheMessageRunsAgain()
    {
        // Arrange. A cancelled append must surface, unlike an ordinary failure.
        var (sut, deps) = CreateSut(AdaptationResponseDto.Adapted(AdaptationKind.Absorb));
        deps.Bus.InvokeForTenantAsync<ConversationTurnPostedResponse>(
                Arg.Any<string>(), Arg.Any<object>(), Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>())
            .Returns<Task<ConversationTurnPostedResponse>>(_ => throw new OperationCanceledException());

        // Act
        var act = async () => await sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task AcknowledgeAsync_StampsLoggedRunSummaryOnAckTurn()
    {
        // Arrange
        var (sut, deps) = CreateSut();

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, Request(), deps.Outcome, TestContext.Current.CancellationToken);

        // Assert. The dispatched ack turn carries the confirmed draft's actuals, km-converted
        // and second-converted, keyed to the committed WorkoutLogId. Record value equality (the
        // default CreateSut() ack content is the fixed "ack" LLM stub response) matches the same
        // pattern the sibling ack-content tests already use.
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                "ack",
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, 5.0, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Complete)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_LoggedRunDistance_ConvertsMilesDraftToKm()
    {
        // Arrange. A miles draft guards the /1000d + unit-conversion path, not a pass-through.
        var (sut, deps) = CreateSut();
        var milesRequest = Request(distanceValue: 3.0, distanceUnit: RunnerDistanceUnit.Miles);
        const double expectedKm = 3.0 * WorkoutDraftUnitConverter.MetersPerMile / 1000d;

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, milesRequest, deps.Outcome, TestContext.Current.CancellationToken);

        // Assert. Same DurationSeconds/OccurredOn/CompletionStatus as the km draft; only the
        // unit-converted DistanceKm differs, guarding the /1000d + Miles conversion specifically.
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                "ack",
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, expectedKm, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Complete)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_LoggedRunCompletionStatus_PassesThroughNonDefaultValue()
    {
        // Arrange. Partial guards the passthrough against a regression that hardcoded Complete
        // (== 0 == default(CompletionStatus)), which every other test's Complete draft can't catch.
        var (sut, deps) = CreateSut();
        var partialRequest = Request(completionStatus: CompletionStatus.Partial);

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, partialRequest, deps.Outcome, TestContext.Current.CancellationToken);

        // Assert. Same distance/duration/date as the default draft; only CompletionStatus differs,
        // guarding the passthrough specifically.
        await deps.Bus.Received(1).InvokeForTenantAsync<ConversationTurnPostedResponse>(
            UserId.ToString(),
            new PostCoachConversationTurn(
                UserId,
                ClientMessageId,
                "ack",
                false,
                LoggedRun: new LoggedRunSummary(WorkoutLogId, 5.0, 1500d, new DateOnly(2026, 6, 24), CompletionStatus.Partial)),
            Arg.Any<CancellationToken>(),
            Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task AcknowledgeAsync_ReadsTheNoteFromTheSavedLog_BecauseTheMessageLeavesItOut()
    {
        // Arrange
        var (sut, deps) = CreateSut();
        var reply = Request();

        // Act
        await sut.AcknowledgeAsync(UserId, WorkoutLogId, reply, deps.Outcome, TestContext.Current.CancellationToken);

        // Assert
        reply.Draft.Notes.Should().BeNull();
        await deps.ContextAssembler.Received(1).ComposeForAckAsync(
            Arg.Is<StructuredLogDraft>(d => d != null && d.Notes == "legs were heavy"),
            AdaptationKind.Absorb,
            Arg.Any<CancellationToken>());
    }

    private static ConfirmedLogReply Request(
        double distanceValue = 5,
        RunnerDistanceUnit distanceUnit = RunnerDistanceUnit.Kilometers,
        CompletionStatus completionStatus = CompletionStatus.Complete) => ConfirmedLogReply.Create(
        ClientMessageId,
        new StructuredLogDraft
        {
            OccurredOn = new DateOnly(2026, 6, 24),
            DistanceValue = distanceValue,
            DistanceUnit = distanceUnit,
            DurationHours = 0,
            DurationMinutes = 25,
            DurationSeconds = 0,
            CompletionStatus = completionStatus,
            Notes = "legs were heavy",
        });

    private static (ConfirmedLogAcknowledger Sut, Deps Deps) CreateSut(AdaptationResponseDto? envelope = null)
    {
        var workoutLogs = Substitute.For<IWorkoutLogRepository>();
        workoutLogs.GetByIdAsync(UserId, WorkoutLogId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<WorkoutLog?>(new WorkoutLog { Notes = "legs were heavy" }));

        var contextAssembler = Substitute.For<IContextAssembler>();
        contextAssembler.ComposeForAckAsync(Arg.Any<StructuredLogDraft>(), Arg.Any<AdaptationKind>(), Arg.Any<CancellationToken>())
            .Returns(new AckPromptComposition("sys", "usr", []));

        var llm = Substitute.For<ICoachingLlm>();
        llm.GenerateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("ack"));

        var bus = Substitute.For<IMessageBus>();
        bus.InvokeForTenantAsync<ConversationTurnPostedResponse>(
                Arg.Any<string>(), Arg.Any<object>(), Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>())
            .Returns(Task.FromResult(new ConversationTurnPostedResponse(Guid.NewGuid())));

        var sut = new ConfirmedLogAcknowledger(
            workoutLogs,
            contextAssembler,
            llm,
            bus,
            NullLogger<ConfirmedLogAcknowledger>.Instance);

        return (sut, new Deps(
            envelope ?? AdaptationResponseDto.Adapted(AdaptationKind.Absorb), contextAssembler, llm, bus));
    }

    private sealed record Deps(
        AdaptationResponseDto Outcome,
        IContextAssembler ContextAssembler,
        ICoachingLlm Llm,
        IMessageBus Bus);
}
