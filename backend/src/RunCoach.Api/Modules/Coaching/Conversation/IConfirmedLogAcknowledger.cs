using RunCoach.Api.Modules.Coaching.Adaptation;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>Posts the coach's reply to a run confirmed in chat.</summary>
public interface IConfirmedLogAcknowledger
{
    /// <summary>
    /// Writes and posts the reply. Only cancellation throws. Any other failure is logged, because
    /// the run is already saved. Repeating the call for the same message posts nothing new.
    /// </summary>
    /// <param name="userId">The runner.</param>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="reply">The confirmed run and its message id.</param>
    /// <param name="outcome">How the review ended.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the reply is posted or its failure is logged.</returns>
    Task AcknowledgeAsync(
        Guid userId,
        Guid workoutLogId,
        ConfirmedLogReply reply,
        AdaptationResponseDto outcome,
        CancellationToken ct);
}
