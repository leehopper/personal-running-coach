using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Coaching.Models.Structured;
using RunCoach.Api.Modules.Training.Plan.Models;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Verify the current week's target against the full revised schedule.
/// Include unchanged workouts as well as the proposed edits. Otherwise an
/// apparently valid target can understate the planned distance.
/// </summary>
/// <remarks>
/// Suppose the proposal edits three runs for a total of 24 km. A fourth run
/// of 6 km stays in the plan. The new weekly target must be 30 km. Only this
/// check has the plan projection needed to count all four workouts.
/// </remarks>
internal static class RestructureConsistencyCheck
{
    /// <summary>
    /// Evaluates the current-week weekly-target ↔ resulting-workout-sum consistency.
    /// </summary>
    /// <param name="proposal">The validated restructure proposal.</param>
    /// <param name="plan">The current plan projection the proposal is applied against.</param>
    /// <param name="currentWeekNumber">The 1-based week the triggering log belongs to.</param>
    /// <returns>The evaluation; <see cref="RestructureConsistencyResult.IsConsistent"/> drives the gate.</returns>
    public static RestructureConsistencyResult Evaluate(
        RestructurePlan proposal,
        PlanProjectionDto plan,
        int currentWeekNumber)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(plan);

        // Only the current week's PROPOSED target can be checked against summed
        // workouts; upcoming weeks carry no materialized micro detail. Collapse
        // duplicate current-week edits last-wins, mirroring the diff calculator.
        int? proposedTargetKm = null;
        foreach (var edit in proposal.RevisedWeeklyTargets.Where(edit => edit.WeekNumber == currentWeekNumber))
        {
            proposedTargetKm = edit.WeeklyTargetKm;
        }

        if (proposedTargetKm is null
            || !plan.MicroWorkoutsByWeek.TryGetValue(currentWeekNumber, out var currentWeek))
        {
            return RestructureConsistencyResult.NotApplicable;
        }

        var resultingSumKm = RestructureWorkoutResolver
            .ResolveResultingWorkouts(proposal.RevisedCurrentWeekWorkouts, currentWeek.Workouts)
            .Where(workout => workout.WorkoutType != WorkoutType.CrossTrain)
            .Sum(workout => workout.TargetDistanceKm);

        return new RestructureConsistencyResult(
            proposedTargetKm.Value == resultingSumKm,
            proposedTargetKm,
            resultingSumKm);
    }
}
