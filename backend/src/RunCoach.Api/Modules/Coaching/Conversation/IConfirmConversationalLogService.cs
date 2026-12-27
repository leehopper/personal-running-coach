namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Saves a workout the runner confirmed in chat and queues its plan review.
/// </summary>
public interface IConfirmConversationalLogService
{
    /// <summary>
    /// Saves the confirmed draft and queues its review. The coach's reply follows the review.
    /// Confirming the same client message id twice saves one log and posts one reply.
    /// </summary>
    /// <param name="userId">The authenticated runner.</param>
    /// <param name="request">The confirmed draft + the card's client message id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved log id.</returns>
    /// <exception cref="System.ArgumentException">A draft value fails a domain invariant (e.g. a negative distance/duration).</exception>
    Task<ConfirmConversationalLogResponseDto> ConfirmAsync(
        Guid userId,
        ConfirmConversationalLogRequestDto request,
        CancellationToken ct);
}
