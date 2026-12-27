using System.Text.Json.Serialization;

namespace RunCoach.Api.Modules.Settings;

/// <summary>
/// The runner's time zone, the body of <c>PUT /api/v1/settings/time-zone</c>.
/// </summary>
/// <param name="TimeZone">The IANA id reported by the runner's device.</param>
public sealed record TimeZoneDto(
    [property: JsonRequired] string TimeZone);
