using RunCoach.Api.Modules.Coaching.Conversation;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>Queues plan reviews for saved workouts and reports how they went.</summary>
public interface IWorkoutReviewService
{
    /// <summary>
    /// Queues a review of a saved log and returns once the message is stored. Calling it again for
    /// a log whose review finished does nothing. After a failure it starts a new review.
    /// </summary>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="userId">The runner who owns the log.</param>
    /// <param name="reply">The chat reply to post after the review, or null when none is due.</param>
    /// <returns>A task that completes when the review is queued.</returns>
    /// <remarks>
    /// There is no cancellation token because the log is already saved. A client that disconnects
    /// must still get its review.
    /// </remarks>
    Task EnqueueAsync(Guid workoutLogId, Guid userId, ConfirmedLogReply? reply);

    /// <summary>Reads the review status for a log the caller has already matched to the runner.</summary>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="userId">The runner who owns the log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status, which is pending when there is no result.</returns>
    Task<WorkoutReviewDto> GetAsync(Guid workoutLogId, Guid userId, CancellationToken ct);
}
