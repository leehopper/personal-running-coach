using System.Diagnostics.CodeAnalysis;

namespace RunCoach.Api.Modules.Settings;

/// <summary>
/// Checks time-zone ids that come from a runner's device or from configuration.
/// </summary>
public static class TimeZoneIds
{
    /// <summary>Longest accepted id. The longest IANA id in use is well under this.</summary>
    public const int MaxLength = 64;

    /// <summary>
    /// Resolves an IANA time-zone id against the runtime's time-zone data. Windows ids
    /// are rejected because they do not resolve on every platform.
    /// </summary>
    /// <param name="timeZoneId">The id to resolve.</param>
    /// <param name="zone">The resolved zone when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the id is a known IANA zone.</returns>
    public static bool TryResolve(string? timeZoneId, [NotNullWhen(true)] out TimeZoneInfo? zone)
    {
        zone = null;
        return !string.IsNullOrWhiteSpace(timeZoneId)
            && timeZoneId.Length <= MaxLength
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out zone)
            && zone.HasIanaId;
    }
}
