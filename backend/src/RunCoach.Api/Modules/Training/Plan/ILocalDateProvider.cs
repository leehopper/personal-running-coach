namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Supplies a runner's calendar "today". Wraps the injected
/// <see cref="System.TimeProvider"/> and the runner's own time zone so callers
/// never reach for <c>DateOnly.FromDateTime(DateTime.UtcNow)</c> — which can resolve
/// a day off near midnight and shift the whole generated plan calendar.
/// </summary>
public interface ILocalDateProvider
{
    /// <summary>
    /// Gets the current calendar date where <paramref name="userId"/> is. Uses the
    /// configured app time zone until the runner's device has reported its own.
    /// </summary>
    /// <param name="userId">The runner whose date is needed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The runner's current calendar date.</returns>
    Task<DateOnly> GetTodayAsync(Guid userId, CancellationToken ct);
}
