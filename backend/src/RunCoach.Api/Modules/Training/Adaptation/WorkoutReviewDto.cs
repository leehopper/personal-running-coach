namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>Response body for <c>GET /api/v1/workouts/logs/{workoutLogId}/review</c>.</summary>
/// <param name="WorkoutLogId">The saved log.</param>
/// <param name="Status">Whether the review is pending, finished or failed.</param>
/// <param name="AdaptationKind">What a finished review decided. Null while pending and after a failure.</param>
public sealed record WorkoutReviewDto(
    Guid WorkoutLogId,
    WorkoutReviewStatus Status,
    AdaptationKind? AdaptationKind);
