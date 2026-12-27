namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>Response body for <c>GET /api/v1/workouts/logs/{workoutLogId}/review</c>.</summary>
/// <param name="WorkoutLogId">The saved log.</param>
/// <param name="Status">Whether the review is pending, finished or failed.</param>
public sealed record WorkoutReviewDto(
    Guid WorkoutLogId,
    WorkoutReviewStatus Status);
