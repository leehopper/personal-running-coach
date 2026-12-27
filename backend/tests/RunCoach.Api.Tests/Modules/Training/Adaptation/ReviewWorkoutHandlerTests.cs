using FluentAssertions;
using Marten;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Conversation;
using RunCoach.Api.Modules.Coaching.Models;
using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;
using Wolverine;

namespace RunCoach.Api.Tests.Modules.Training.Adaptation;

/// <summary>Unit tests for what <see cref="ReviewWorkoutHandler"/> records, posts and retries.</summary>
public sealed class ReviewWorkoutHandlerTests
{
    private static readonly Guid UserId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid WorkoutLogId = new("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly ConfirmedLogReply Reply = new(
        new Guid("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
        new StructuredLogDraft
        {
            OccurredOn = new DateOnly(2026, 6, 24),
            DistanceValue = 5,
            DistanceUnit = RunnerDistanceUnit.Kilometers,
            DurationHours = 0,
            DurationMinutes = 25,
            DurationSeconds = 0,
            CompletionStatus = CompletionStatus.Complete,
            Notes = null,
        });

    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly IAdaptationEvaluationDispatcher _dispatcher = Substitute.For<IAdaptationEvaluationDispatcher>();
    private readonly IConfirmedLogAcknowledger _acknowledger = Substitute.For<IConfirmedLogAcknowledger>();

    [Fact]
    public async Task Handle_Reviewed_PostsTheReply_ThenStoresTheResult()
    {
        // Arrange
        var outcome = AdaptationResponseDto.Adapted(AdaptationKind.Nudge);
        _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>()).Returns(outcome);

        // Act
        await HandleAsync(Reply);

        // Assert
        Received.InOrder(() =>
        {
            _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>());
            _acknowledger.AcknowledgeAsync(UserId, WorkoutLogId, Reply, outcome, Arg.Any<CancellationToken>());
            _session.Store(Arg.Any<WorkoutReviewDocument[]>());
        });
        StoredReview().Should().Match<WorkoutReviewDocument>(
            r => r.Status == WorkoutReviewStatus.Reviewed && r.AdaptationKind == AdaptationKind.Nudge);
    }

    [Fact]
    public async Task Handle_FormSave_PostsNoReply()
    {
        // Arrange
        _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>())
            .Returns(AdaptationResponseDto.Adapted(AdaptationKind.Absorb));

        // Act
        await HandleAsync(reply: null);

        // Assert
        _acknowledger.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FaultBeforeTheLastAttempt_Rethrows_AndRecordsNothing()
    {
        // Arrange
        _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("database blip"));

        // Act
        var act = () => HandleAsync(Reply, attempts: ReviewWorkoutHandler.MaxAttempts - 1);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _acknowledger.ReceivedCalls().Should().BeEmpty();
        _session.DidNotReceive().Store(Arg.Any<WorkoutReviewDocument[]>());
    }

    [Fact]
    public async Task Handle_FaultOnTheLastAttempt_RecordsAFailedReview_AndStillReplies()
    {
        // Arrange
        _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("database down"));

        // Act
        await HandleAsync(Reply, attempts: ReviewWorkoutHandler.MaxAttempts);

        // Assert
        StoredReview().Status.Should().Be(WorkoutReviewStatus.Failed);
        await _acknowledger.Received(1).AcknowledgeAsync(
            UserId,
            WorkoutLogId,
            Reply,
            Arg.Is<AdaptationResponseDto>(o => o != null && o.Kind == AdaptationResponseKind.Error),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShutdownOnTheLastAttempt_Rethrows_SoTheReviewRunsAfterRestart()
    {
        // Arrange
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        _dispatcher.EvaluateAsync(WorkoutLogId, UserId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(stopping.Token));

        // Act
        var act = () => HandleAsync(Reply, ReviewWorkoutHandler.MaxAttempts, stopping.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        _session.DidNotReceive().Store(Arg.Any<WorkoutReviewDocument[]>());
    }

    [Fact]
    public async Task Handle_AlreadyReviewed_DoesNothing()
    {
        // Arrange
        _session.LoadAsync<WorkoutReviewDocument>(WorkoutLogId, Arg.Any<CancellationToken>())
            .Returns(new WorkoutReviewDocument(
                WorkoutLogId, WorkoutReviewStatus.Reviewed, AdaptationKind.Absorb, DateTimeOffset.UnixEpoch));

        // Act
        await HandleAsync(Reply);

        // Assert
        _dispatcher.ReceivedCalls().Should().BeEmpty();
        _acknowledger.ReceivedCalls().Should().BeEmpty();
    }

    private Task HandleAsync(ConfirmedLogReply? reply, int attempts = 1, CancellationToken? ct = null) =>
        ReviewWorkoutHandler.Handle(
            new ReviewWorkout(WorkoutLogId, UserId, reply),
            new Envelope { Attempts = attempts },
            _session,
            _dispatcher,
            _acknowledger,
            TimeProvider.System,
            NullLogger<ReviewWorkoutHandler>.Instance,
            ct ?? TestContext.Current.CancellationToken);

    private WorkoutReviewDocument StoredReview() =>
        _session.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IDocumentSession.Store))
            .SelectMany(c => (WorkoutReviewDocument[])c.GetArguments()[0]!)
            .Should().ContainSingle().Subject;
}
