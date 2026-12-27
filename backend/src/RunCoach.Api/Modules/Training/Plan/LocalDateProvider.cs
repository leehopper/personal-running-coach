using Microsoft.Extensions.Options;
using RunCoach.Api.Modules.Settings;

namespace RunCoach.Api.Modules.Training.Plan;

/// <inheritdoc />
public sealed partial class LocalDateProvider : ILocalDateProvider
{
    private readonly TimeProvider _timeProvider;
    private readonly IUserSettingsService _userSettings;
    private readonly ILogger<LocalDateProvider> _logger;
    private readonly TimeZoneInfo _fallbackZone;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalDateProvider"/> class.
    /// </summary>
    /// <param name="timeProvider">The UTC clock source.</param>
    /// <param name="settings">App clock settings supplying the fallback IANA time-zone id.</param>
    /// <param name="userSettings">Source of each runner's own time zone.</param>
    /// <param name="logger">Logger.</param>
    public LocalDateProvider(
        TimeProvider timeProvider,
        IOptions<AppClockSettings> settings,
        IUserSettingsService userSettings,
        ILogger<LocalDateProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(userSettings);
        ArgumentNullException.ThrowIfNull(logger);

        _timeProvider = timeProvider;
        _userSettings = userSettings;
        _logger = logger;
        _fallbackZone = TimeZoneInfo.FindSystemTimeZoneById(settings.Value.TimeZone);
    }

    /// <inheritdoc />
    public async Task<DateOnly> GetTodayAsync(Guid userId, CancellationToken ct)
    {
        var stored = await _userSettings.GetTimeZoneAsync(userId, ct).ConfigureAwait(false);
        if (!TimeZoneIds.TryResolve(stored, out var zone))
        {
            if (stored is not null)
            {
                LogUnresolvableTimeZone(_logger, userId);
            }

            zone = _fallbackZone;
        }

        // Converting from UTC is never ambiguous, so the days when clocks change need no special case.
        var localNow = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), zone);
        return DateOnly.FromDateTime(localNow.DateTime);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Stored time zone for user {UserId} no longer resolves; using the app time zone.")]
    private static partial void LogUnresolvableTimeZone(ILogger logger, Guid userId);
}
