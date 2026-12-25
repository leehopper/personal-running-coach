namespace RunCoach.Api.Modules.Training.Workouts;

/// <summary>
/// Request body for <c>POST /api/v1/workouts/logs/query</c>.
/// Keyset paging uses the cursor from the previous page and an optional
/// page size. Omit the cursor to start with the newest workout. The server
/// limits the page size and sorts by date and then ID.
/// </summary>
/// <param name="Limit">Requested page size; null applies the server default. Clamped to the server's [1, max] bound.</param>
/// <param name="Cursor">Opaque keyset cursor from a prior page's <c>nextCursor</c>; null/empty starts at the newest log.</param>
public sealed record QueryWorkoutLogsRequestDto(int? Limit, string? Cursor);
