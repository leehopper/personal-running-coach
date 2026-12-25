namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Code handles levels 0 and 1. Levels 2 and 3 use the same restructure path.
/// Explicit values preserve the integers stored in events.
/// </summary>
public enum EscalationLevel
{
    /// <summary>Level 0, actuals within band; log only, no plan change, no turn.</summary>
    Absorb = 0,

    /// <summary>Level 1, deterministic micro-adjust (swap 1–2 workouts); no LLM.</summary>
    MicroAdjust = 1,

    /// <summary>Level 2, week restructure; the first level requiring an LLM call.</summary>
    Restructure = 2,

    /// <summary>Level 3, phase reconsider; folded into <see cref="Restructure"/>.</summary>
    PhaseReconsider = 3,

    /// <summary>Level 4, plan overhaul requiring explicit user confirmation.</summary>
    PlanOverhaul = 4,
}
