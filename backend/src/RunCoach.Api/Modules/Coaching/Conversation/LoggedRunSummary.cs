using RunCoach.Api.Modules.Training.Workouts;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Stores the confirmed workout on the coach turn so the browser can rebuild the receipt from
/// the timeline alone.
/// </summary>
/// <param name="WorkoutLogId">The id of the committed <c>WorkoutLog</c> this turn acknowledges.</param>
/// <param name="DistanceKm">The confirmed distance in kilometers (server-converted from the runner-stated unit).</param>
/// <param name="DurationSeconds">The confirmed elapsed time in seconds.</param>
/// <param name="OccurredOn">The calendar date the workout occurred on.</param>
/// <param name="CompletionStatus">How completely the workout was carried out.</param>
public sealed record LoggedRunSummary(
    Guid WorkoutLogId,
    double DistanceKm,
    double DurationSeconds,
    DateOnly OccurredOn,
    CompletionStatus CompletionStatus);
