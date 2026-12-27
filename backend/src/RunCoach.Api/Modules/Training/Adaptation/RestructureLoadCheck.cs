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
/// and is not a rise. A run given only by time counts at an estimated distance, so it
/// cannot be added unseen. Cross-training is not running load.
/// </remarks>
internal static class RestructureLoadCheck
{
    /// <summary>The pace assumed for a proposed run that has minutes but no distance.</summary>
    private const int FastMinutesPerKm = 4;

    /// <summary>The pace assumed for a planned run that has minutes but no distance.</summary>
    private const int SlowMinutesPerKm = 10;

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
            Measure(changes, IsRun, "running distance" + scope)
            ?? Measure(changes, IsHard, "hard running distance" + scope)
            ?? Measure(changes, IsFast, "interval distance" + scope);

        RestructureLoadIncrease? Measure(
            IReadOnlyList<WorkoutChange> changes, Func<WorkoutType, bool> counts, string name)
        {
            var increase = changes.Sum(change => Rise(change, counts));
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

    // A run without a distance is estimated so the doubt never hides a rise: fast when proposed, slow
    // when replaced. Two runs given by time use the same pace, so equal minutes stay equal.
    private static int Rise(WorkoutChange change, Func<WorkoutType, bool> counts)
    {
        var replacedPace = IsTimeOnly(change.After) ? FastMinutesPerKm : SlowMinutesPerKm;
        return Km(change.After, counts, FastMinutesPerKm) - Km(change.Before, counts, replacedPace);
    }

    // A negative distance or time from the model counts as zero, so it cannot offset another day.
    private static int Km(WorkoutOutput? workout, Func<WorkoutType, bool> counts, int minutesPerKm)
    {
        if (workout is null || !counts(workout.WorkoutType))
        {
            return 0;
        }

        return IsTimeOnly(workout)
            ? (int)Math.Ceiling(workout.TargetDurationMinutes / (double)minutesPerKm)
            : Math.Max(0, workout.TargetDistanceKm);
    }

    private static bool IsTimeOnly(WorkoutOutput? workout) =>
        workout is { TargetDistanceKm: <= 0, TargetDurationMinutes: > 0 };

    private static bool IsRun(WorkoutType type) => type != WorkoutType.CrossTrain;

    private static bool IsHard(WorkoutType type) => type == WorkoutType.Tempo || IsFast(type);

    private static bool IsFast(WorkoutType type) => type is WorkoutType.Interval or WorkoutType.Repetition;
}
