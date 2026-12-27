using RunCoach.Api.Modules.Coaching.Adaptation;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// How the latest review of a workout ended. A log with no document has not been reviewed yet.
/// </summary>
/// <param name="WorkoutLogId">The reviewed log. The document id.</param>
/// <param name="Status">Either <see cref="WorkoutReviewStatus.Reviewed"/> or <see cref="WorkoutReviewStatus.Failed"/>.</param>
/// <param name="AdaptationKind">What the review decided, or null when it failed.</param>
/// <param name="CompletedAt">When the review ended.</param>
public sealed record WorkoutReviewDocument(
    [property: JasperFx.Identity] Guid WorkoutLogId,
    WorkoutReviewStatus Status,
    AdaptationKind? AdaptationKind,
    DateTimeOffset CompletedAt)
{
    /// <summary>Maps the adaptation's response to the stored result.</summary>
    /// <param name="workoutLogId">The reviewed log.</param>
    /// <param name="outcome">The adaptation's response.</param>
    /// <param name="completedAt">When the review ended.</param>
    /// <returns>The document to store.</returns>
    public static WorkoutReviewDocument From(
        Guid workoutLogId, AdaptationResponseDto outcome, DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        return new WorkoutReviewDocument(
            workoutLogId,
            outcome.Kind == AdaptationResponseKind.Adapted ? WorkoutReviewStatus.Reviewed : WorkoutReviewStatus.Failed,
            outcome.AdaptationKind,
            completedAt);
    }
}
