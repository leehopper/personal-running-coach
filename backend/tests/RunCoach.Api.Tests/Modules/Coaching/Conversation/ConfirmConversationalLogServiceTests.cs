using FluentAssertions;
using NSubstitute;
using RunCoach.Api.Modules.Coaching.Conversation;
using RunCoach.Api.Modules.Coaching.Models;
using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;

namespace RunCoach.Api.Tests.Modules.Coaching.Conversation;

/// <summary>
/// Unit tests for <see cref="ConfirmConversationalLogService"/>: it saves the confirmed draft and
/// queues the review and reply. The full path lives in the integration suite.
/// </summary>
public sealed class ConfirmConversationalLogServiceTests
{
    private static readonly Guid UserId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ClientMessageId = new("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid WorkoutLogId = new("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public async Task ConfirmAsync_SavesTheDraft_ThenQueuesTheReviewWithoutTheNote()
    {
        // Arrange
        var (sut, logs, reviews) = CreateSut();
        var draft = Draft();

        // Act
        var response = await sut.ConfirmAsync(
            UserId,
            new ConfirmConversationalLogRequestDto(draft, ClientMessageId),
            TestContext.Current.CancellationToken);

        // Assert. The queued message is stored and logged on failure, so it must not hold the note.
        response.Should().Be(new ConfirmConversationalLogResponseDto(WorkoutLogId));
        Received.InOrder(() =>
        {
            logs.CreateAsync(UserId, Arg.Any<CreateWorkoutLogRequestDto>(), Arg.Any<CancellationToken>());
            reviews.EnqueueAsync(
                WorkoutLogId, UserId, new ConfirmedLogReply(ClientMessageId, draft with { Notes = null }));
        });
    }

    [Fact]
    public async Task ConfirmAsync_DerivesEfIdempotencyKeyFromClientMessageId_AndConvertsUnits()
    {
        // Arrange
        var (sut, logs, _) = CreateSut();
        var expectedKey = ConversationTurnId.DeriveWorkoutLogIdempotencyKey(ClientMessageId);

        // Act, 5 km / 25 min draft.
        await sut.ConfirmAsync(
            UserId,
            new ConfirmConversationalLogRequestDto(Draft(), ClientMessageId),
            TestContext.Current.CancellationToken);

        // Assert. The create request carries the DERIVED EF key (not the clientMessageId) and the
        // server-side SI conversion (5 km -> 5000 m, 25 min -> 1500 s).
        await logs.Received(1).CreateAsync(
            UserId,
            Arg.Is<CreateWorkoutLogRequestDto>(r =>
                r != null
                && r.IdempotencyKey == expectedKey
                && Math.Abs(r.DistanceMeters - 5000) < 0.0001
                && Math.Abs(r.DurationSeconds - 1500) < 0.0001
                && r.Notes == "legs were heavy"),
            Arg.Any<CancellationToken>());
    }

    private static StructuredLogDraft Draft() => new()
    {
        OccurredOn = new DateOnly(2026, 6, 24),
        DistanceValue = 5,
        DistanceUnit = RunnerDistanceUnit.Kilometers,
        DurationHours = 0,
        DurationMinutes = 25,
        DurationSeconds = 0,
        CompletionStatus = CompletionStatus.Complete,
        Notes = "legs were heavy",
    };

    private static (ConfirmConversationalLogService Sut, IWorkoutLogService Logs, IWorkoutReviewService Reviews) CreateSut()
    {
        var logs = Substitute.For<IWorkoutLogService>();
        logs.CreateAsync(Arg.Any<Guid>(), Arg.Any<CreateWorkoutLogRequestDto>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(WorkoutLogId));
        var reviews = Substitute.For<IWorkoutReviewService>();

        return (new ConfirmConversationalLogService(logs, reviews), logs, reviews);
    }
}
