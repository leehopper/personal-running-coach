namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Clock settings bound from the App section.
/// </summary>
public sealed record AppClockSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "App";

    /// <summary>
    /// Gets IANA time-zone id used to derive the app-local calendar day from UTC.
    /// Defaults to <c>America/New_York</c> when unconfigured.
    /// </summary>
    public string TimeZone { get; init; } = "America/New_York";
}
