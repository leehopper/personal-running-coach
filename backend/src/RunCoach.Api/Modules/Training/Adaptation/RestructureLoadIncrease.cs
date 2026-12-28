namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>A rise in training load that <see cref="RestructureLoadCheck"/> measured in a proposed plan change.</summary>
/// <param name="WeekNumber">The 1-based plan week that gets harder.</param>
/// <param name="Measure">What rose, in words fit for a log line.</param>
/// <param name="IncreaseKm">The size of the rise in kilometers. Always positive.</param>
internal readonly record struct RestructureLoadIncrease(int WeekNumber, string Measure, int IncreaseKm);
