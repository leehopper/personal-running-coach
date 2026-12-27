using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Measures how a restructure changes training load, from the difference that would be saved.
/// The handler uses it after a safety warning, so the answer never depends on the load change
/// the model declares.
/// </summary>
/// <remarks>
/// Each week is judged alone, so a cut in one week cannot hide a rise in another. Paces and
/// minutes are not compared: easing a tempo run into an easy run of the same length adds minutes
/// and is not a rise. A run given only by time counts at <see cref="MinutesPerKm"/>, so it cannot
/// be added unseen. Cross-training is not running load.
/// </remarks>
internal static class RestructureLoadCheck
{
    /// <summary>The pace assumed for a run that has minutes but no distance.</summary>
    private const int MinutesPerKm = 5;

    /// <summary>Finds the first rise in load, if there is one.</summary>
    /// <param name="diff">The computed difference between the current plan and the proposal.</param>
    /// <param name="currentWeekNumber">The 1-based week of the logged run.</param>
    /// <param name="firstDayAhead">The first day of the current week the runner can still run (0=Sunday). Above 6 when none is left.</param>
    /// <param name="currentWeekHasWorkouts">Whether the plan holds daily workouts for the current week.</param>
    /// <returns>The rise, or null when no week gets harder.</returns>
    public static RestructureLoadIncrease? FindIncrease(
        PlanAdaptationDiff diff,
        int currentWeekNumber,
        int firstDayAhead,
        bool currentWeekHasWorkouts)
    {
        ArgumentNullException.ThrowIfNull(diff);

        // The days ahead are also measured alone. A cut to a day that has passed must not make
        // room for more running on the days ahead.
        var changesAhead = diff.WorkoutChanges.Where(change => change.DayOfWeek >= firstDayAhead).ToList();

        return WorkoutRise(diff.WorkoutChanges, string.Empty)
            ?? WorkoutRise(changesAhead, " on the days ahead")
            ?? TargetRise();

        RestructureLoadIncrease? WorkoutRise(IReadOnlyList<WorkoutChange> changes, string scope) =>
            Rise(changes, RunningKm, "running distance" + scope)
            ?? Rise(changes, HardKm, "hard running distance" + scope)
            ?? Rise(changes, FastKm, "interval distance" + scope);

        RestructureLoadIncrease? Rise(
            IReadOnlyList<WorkoutChange> changes, Func<WorkoutOutput?, int> measure, string name)
        {
            var increase = changes.Sum(change => measure(change.After) - measure(change.Before));
            return increase > 0 ? new RestructureLoadIncrease(currentWeekNumber, name, increase) : null;
        }

        // A week with daily workouts is measured by them. Its old target can differ from their sum,
        // and RestructureConsistencyCheck already ties the new target to the workouts.
        RestructureLoadIncrease? TargetRise()
        {
            var raised = diff.WeeklyTargetChanges.FirstOrDefault(change =>
                change.AfterWeeklyTargetKm > change.BeforeWeeklyTargetKm
                && !(currentWeekHasWorkouts && change.WeekNumber == currentWeekNumber));
            return raised is null
                ? null
                : new RestructureLoadIncrease(
                    raised.WeekNumber, "weekly target", raised.AfterWeeklyTargetKm - raised.BeforeWeeklyTargetKm);
        }
    }

    // A negative distance or time from the model counts as zero, so it cannot offset another day.
    private static int RunningKm(WorkoutOutput? workout) => workout switch
    {
        null or { WorkoutType: WorkoutType.CrossTrain } => 0,
        { TargetDistanceKm: > 0 } => workout.TargetDistanceKm,
        { TargetDurationMinutes: > 0 } => Math.Max(1, workout.TargetDurationMinutes / MinutesPerKm),
        _ => 0,
    };

    private static int HardKm(WorkoutOutput? workout) =>
        workout?.WorkoutType is WorkoutType.Tempo or WorkoutType.Interval or WorkoutType.Repetition
            ? RunningKm(workout)
            : 0;

    private static int FastKm(WorkoutOutput? workout) =>
        workout?.WorkoutType is WorkoutType.Interval or WorkoutType.Repetition ? RunningKm(workout) : 0;
}
