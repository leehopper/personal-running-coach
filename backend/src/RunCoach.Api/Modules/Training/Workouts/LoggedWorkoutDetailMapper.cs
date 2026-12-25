using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Models;

namespace RunCoach.Api.Modules.Training.Workouts;

/// <summary>
/// Maps a workout log to the detail view used in recent coaching context. An off-plan run can
/// lack a prescription.
/// </summary>
public static class LoggedWorkoutDetailMapper
{
    /// <summary>
    /// The workout-type label used for an off-plan log with no prescribed type, per the
    /// <see cref="LoggedWorkoutDetail"/> contract ("a generic label such as Run").
    /// </summary>
    public const string OffPlanWorkoutType = "Run";

    /// <summary>Projects a <see cref="WorkoutLog"/> entity onto a <see cref="LoggedWorkoutDetail"/>.</summary>
    /// <param name="log">The persisted workout-log entity (its complex <c>Prescription</c> may be null).</param>
    /// <returns>The decoupled view, using the prescribed workout type when on-plan or <see cref="OffPlanWorkoutType"/> when off-plan.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="log"/> is null.</exception>
    public static LoggedWorkoutDetail ToLoggedWorkoutDetail(WorkoutLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        var workoutType = log.Prescription?.WorkoutType.ToString() ?? OffPlanWorkoutType;

        return new LoggedWorkoutDetail(
            log.OccurredOn,
            workoutType,
            log.Distance,
            log.Duration,
            WorkoutMetricsProjection.ToDisplayMetrics(log.Metrics),
            log.Notes);
    }
}
