namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Records the difference between two projected schedules. The client uses
/// these fields to show changed workouts and weekly targets without parsing
/// the coach's prose. An unchanged plan produces no adaptation event.
/// </summary>
/// <param name="WorkoutChanges">The current-week micro workout swaps.</param>
/// <param name="WeeklyTargetChanges">The upcoming-week meso volume-target edits.</param>
public sealed record PlanAdaptationDiff(
    IReadOnlyList<WorkoutChange> WorkoutChanges,
    IReadOnlyList<WeeklyTargetChange> WeeklyTargetChanges)
{
    /// <summary>Gets an empty diff (no changes), the canonical "nothing applied" value.</summary>
    public static PlanAdaptationDiff Empty { get; } = new([], []);
}
