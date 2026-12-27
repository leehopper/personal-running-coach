using Marten;
using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Conversation;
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

    /// <summary>
    /// Upper bound for one attempt. Wolverine's 60 second default is shorter than one model call,
    /// and a review can make two of them, each with retries.
    /// </summary>
    private const int ExecutionTimeoutSeconds = 20 * 60;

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
        IConfirmedLogAcknowledger acknowledger,
        TimeProvider timeProvider,
        ILogger<ReviewWorkoutHandler> logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(acknowledger);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        // A double save or a redelivery can queue the same review twice. Stop before a second model call.
        var previous = await session
            .LoadAsync<WorkoutReviewDocument>(message.WorkoutLogId, ct)
            .ConfigureAwait(false);
        if (previous is { Status: WorkoutReviewStatus.Reviewed })
        {
            return;
        }

        AdaptationResponseDto outcome;
        try
        {
            outcome = await dispatcher.EvaluateAsync(message.WorkoutLogId, message.UserId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (envelope.Attempts >= MaxAttempts && !ct.IsCancellationRequested)
        {
            // Earlier attempts rethrow and are retried. A shutdown also rethrows, so the stored
            // message runs again after the restart.
            LogReviewFailed(logger, message.WorkoutLogId, ex);
            outcome = new AdaptationResponseDto { Kind = AdaptationResponseKind.Error };
        }

        // Reply after the review commits, so the reply never comes before a safety message.
        if (message.Reply is { } reply)
        {
            await acknowledger
                .AcknowledgeAsync(message.UserId, message.WorkoutLogId, reply, outcome, ct)
                .ConfigureAwait(false);
        }

        session.Store(WorkoutReviewDocument.From(message.WorkoutLogId, outcome, timeProvider.GetUtcNow()));
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Plan review failed after its last attempt for workout log {WorkoutLogId}; the saved log is unaffected.")]
    private static partial void LogReviewFailed(ILogger logger, Guid workoutLogId, Exception exception);
}
