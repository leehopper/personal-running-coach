using RunCoach.Api.Modules.Training.Models;

namespace RunCoach.Api.Modules.Coaching.Sanitization;

/// <summary>
/// Sanitizes notes and text metrics before the prompt includes recent workouts.
/// </summary>
public interface IRecentLogSanitizer
{
    /// <summary>
    /// Returns a copy of <paramref name="detail"/> with its note and free-text
    /// metric values sanitized for prompt assembly. Numeric metric values are
    /// passed through unchanged.
    /// </summary>
    /// <param name="detail">The recent-log view to sanitize.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A sanitized copy of the detail.</returns>
    ValueTask<LoggedWorkoutDetail> SanitizeAsync(LoggedWorkoutDetail detail, CancellationToken ct = default);
}
