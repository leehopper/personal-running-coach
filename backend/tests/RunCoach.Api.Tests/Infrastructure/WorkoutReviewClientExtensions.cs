using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using RunCoach.Api.Modules.Training.Adaptation;

namespace RunCoach.Api.Tests.Infrastructure;

/// <summary>
/// Reads the background plan review through the endpoint the web app polls. Tests that save a
/// run must wait for its review before they end, or the review runs against the next test's data.
/// </summary>
internal static class WorkoutReviewClientExtensions
{
    private static readonly TimeSpan ReviewTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Reads the review status once.</summary>
    /// <param name="client">A signed-in client.</param>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The current status.</returns>
    public static async Task<WorkoutReviewDto> GetReviewAsync(
        this HttpClient client, Guid workoutLogId, CancellationToken ct)
    {
        using var response = await client.GetAsync($"/api/v1/workouts/logs/{workoutLogId}/review", ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var review = await response.Content.ReadFromJsonAsync<WorkoutReviewDto>(cancellationToken: ct);
        return review!;
    }

    /// <summary>Reads what the review decided from its stored result. The endpoint reports only the status.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="userId">The runner who owns the log.</param>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The decision, or null when the review is pending or failed.</returns>
    public static async Task<AdaptationKind?> GetReviewDecisionAsync(
        this IServiceProvider services, Guid userId, Guid workoutLogId, CancellationToken ct)
    {
        await using var session = services.GetRequiredService<IDocumentStore>().QuerySession(userId.ToString());
        var review = await session.LoadAsync<WorkoutReviewDocument>(workoutLogId, ct);
        return review?.AdaptationKind;
    }

    /// <summary>Waits until the review is no longer pending.</summary>
    /// <param name="client">A signed-in client.</param>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The final status.</returns>
    public static async Task<WorkoutReviewDto> WaitForReviewAsync(
        this HttpClient client, Guid workoutLogId, CancellationToken ct)
    {
        WorkoutReviewDto? review = null;
        await AsyncWait.UntilAsync(
            async () =>
            {
                review = await client.GetReviewAsync(workoutLogId, ct);
                return review.Status != WorkoutReviewStatus.Pending;
            },
            ReviewTimeout,
            "the background review must finish",
            ct);
        return review!;
    }

    /// <summary>Waits for the review of the run that a save or confirm response names.</summary>
    /// <param name="client">A signed-in client.</param>
    /// <param name="saved">The response, whose body the caller can still read afterward.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The final status.</returns>
    public static async Task<WorkoutReviewDto> WaitForReviewAsync(
        this HttpClient client, HttpResponseMessage saved, CancellationToken ct)
    {
        // Read as a string, because reading JSON from the content closes its stream.
        using var body = JsonDocument.Parse(await saved.Content.ReadAsStringAsync(ct));
        return await client.WaitForReviewAsync(body.RootElement.GetProperty("workoutLogId").GetGuid(), ct);
    }
}
