using Microsoft.EntityFrameworkCore;
using RunCoach.Api.Infrastructure;
using RunCoach.Api.Modules.Coaching.Onboarding.Models;

namespace RunCoach.Api.Modules.Settings;

/// <summary>
/// Default <see cref="IUserSettingsService"/>. A plain EF read/upsert on the
/// user-keyed <see cref="UserSettings"/> row, no projection, no Wolverine, no
/// LLM. Reads default to Kilometers for a row-less runner; writes upsert
/// last-write-wins and stamp the audit timestamps from the injected
/// <see cref="TimeProvider"/>.
/// </summary>
public sealed class UserSettingsService(
    RunCoachDbContext db,
    TimeProvider timeProvider) : IUserSettingsService
{
    private readonly RunCoachDbContext _db = db;
    private readonly TimeProvider _timeProvider = timeProvider;

    /// <inheritdoc />
    public async Task<PreferredUnits> GetPreferredUnitsAsync(Guid userId, CancellationToken ct)
    {
        var row = await _db.UserSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, ct)
            .ConfigureAwait(false);

        return row?.PreferredUnits ?? PreferredUnits.Kilometers;
    }

    /// <inheritdoc />
    public Task SetPreferredUnitsAsync(Guid userId, PreferredUnits preferredUnits, CancellationToken ct) =>
        UpsertAsync(userId, row => row.PreferredUnits = preferredUnits, ct);

    /// <inheritdoc />
    public async Task<string?> GetTimeZoneAsync(Guid userId, CancellationToken ct) =>
        await _db.UserSettings
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => s.TimeZone)
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task SetTimeZoneAsync(Guid userId, string timeZone, CancellationToken ct)
    {
        // The device reports its zone on every app load, so skip the write when nothing changed.
        var current = await GetTimeZoneAsync(userId, ct).ConfigureAwait(false);
        if (!string.Equals(current, timeZone, StringComparison.Ordinal))
        {
            await UpsertAsync(userId, row => row.TimeZone = timeZone, ct).ConfigureAwait(false);
        }
    }

    private async Task UpsertAsync(Guid userId, Action<UserSettings> apply, CancellationToken ct)
    {
        var now = _timeProvider.GetUtcNow();

        var existing = await _db.UserSettings
            .SingleOrDefaultAsync(s => s.UserId == userId, ct)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            apply(existing);
            existing.ModifiedOn = now;
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
            return;
        }

        var inserted = new UserSettings
        {
            UserId = userId,
            CreatedOn = now,
            ModifiedOn = now,
        };
        apply(inserted);
        _db.UserSettings.Add(inserted);

        try
        {
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // A concurrent first write inserted the row first (unique PK on UserId).
            // Detach the failed insert, reload the winner, and apply our value so the
            // documented last-write-wins semantics hold under the race rather than
            // surfacing a 500. Only the changed setting is applied, so a unit write and
            // a time-zone write that race both survive. A genuine non-conflict fault
            // re-throws when the reload finds no row.
            _db.Entry(inserted).State = EntityState.Detached;
            var winner = await _db.UserSettings
                .SingleAsync(s => s.UserId == userId, ct)
                .ConfigureAwait(false);
            apply(winner);
            winner.ModifiedOn = now;
            await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }
}
