namespace RunCoach.Api.Modules.Training.Workouts;

/// <summary>
/// Response body for <c>POST /api/v1/workouts/logs</c>. The run is saved. Its review is queued, and
/// the client follows it at <c>GET /api/v1/workouts/logs/{workoutLogId}/review</c>.
/// </summary>
/// <param name="WorkoutLogId">The saved log id. A repeated idempotency key returns the original id.</param>
public sealed record CreateWorkoutLogResponseDto(Guid WorkoutLogId);
