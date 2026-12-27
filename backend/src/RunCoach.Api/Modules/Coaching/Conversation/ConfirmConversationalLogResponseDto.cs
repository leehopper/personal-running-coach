namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Response for <c>POST /api/v1/conversation/logs/confirm</c>. The run is saved. Its review is
/// queued, and the client follows it at <c>GET /api/v1/workouts/logs/{workoutLogId}/review</c>.
/// </summary>
/// <param name="WorkoutLogId">The saved log id. A repeated confirm returns the original id.</param>
public sealed record ConfirmConversationalLogResponseDto(Guid WorkoutLogId);
