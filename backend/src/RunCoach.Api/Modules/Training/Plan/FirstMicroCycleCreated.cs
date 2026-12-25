using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Stores the first week's workouts. Weeks 2 through 4 start with weekly templates.
/// </summary>
/// <param name="Micro">The week-1 workout list from the micro-tier LLM call.</param>
public sealed record FirstMicroCycleCreated(
    MicroWorkoutListOutput Micro);
