using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Saves a confirmed draft as a workout and queues the same review the log form uses. The coach's
/// reply is posted when that review ends.
/// </summary>
public sealed class ConfirmConversationalLogService(
    IWorkoutLogService workoutLogService,
    IWorkoutReviewService reviews) : IConfirmConversationalLogService
{
    /// <inheritdoc />
    public async Task<ConfirmConversationalLogResponseDto> ConfirmAsync(
        Guid userId,
        ConfirmConversationalLogRequestDto request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The key derives from the card's message id, so confirming twice saves one log.
        var idempotencyKey = ConversationTurnId.DeriveWorkoutLogIdempotencyKey(request.ClientMessageId);
        var createRequest = StructuredLogDraftMapper.ToCreateWorkoutLogRequest(request.Draft, idempotencyKey);

        var workoutLogId = await workoutLogService.CreateAsync(userId, createRequest, ct).ConfigureAwait(false);
        await reviews
            .EnqueueAsync(workoutLogId, userId, ConfirmedLogReply.Create(request.ClientMessageId, request.Draft))
            .ConfigureAwait(false);

        return new ConfirmConversationalLogResponseDto(workoutLogId);
    }
}
