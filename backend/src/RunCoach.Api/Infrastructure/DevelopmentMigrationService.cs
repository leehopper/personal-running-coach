using Microsoft.EntityFrameworkCore;

namespace RunCoach.Api.Infrastructure;

/// <summary>
/// Applies pending EF Core migrations on startup in Development environments.
/// Register the worker as a hosted service so tests can intercept startup
/// before migrations run. This avoids blocking the entry point between
/// <c>builder.Build()</c> and <c>app.RunAsync()</c>. EF Core 10's
/// production migrations ship as an <c>efbundle</c> step in the deploy
/// pipeline.
///
/// Let migration failures propagate. The host logs the error and stops startup.
/// </summary>
public sealed partial class DevelopmentMigrationService(
    IServiceProvider services,
    ILogger<DevelopmentMigrationService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RunCoachDbContext>();

        LogApplyingMigrations(logger);
        await db.Database.MigrateAsync(cancellationToken);
        LogMigrationsApplied(logger);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Applying EF Core migrations for RunCoachDbContext")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Information,
        Message = "EF Core migrations applied for RunCoachDbContext")]
    private static partial void LogMigrationsApplied(ILogger logger);
}
