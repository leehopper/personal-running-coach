using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Records one weekly template. The generator appends four templates after PlanGenerated.
/// </summary>
/// <param name="WeekIndex">One-based week number.</param>
/// <param name="Meso">The week-template output from the meso-tier LLM call.</param>
public sealed record MesoCycleCreated(
    int WeekIndex,
    MesoWeekOutput Meso);
