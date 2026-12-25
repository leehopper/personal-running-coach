namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Identifies a prescribed slot by week and weekday. Weeks start at 1 and Sunday is day 0.
/// </summary>
/// <param name="WeekNumber">1-based week index within the plan.</param>
/// <param name="DayOfWeek">Day of week, 0 = Sunday through 6 = Saturday.</param>
public readonly record struct PlanSlot(int WeekNumber, int DayOfWeek);
