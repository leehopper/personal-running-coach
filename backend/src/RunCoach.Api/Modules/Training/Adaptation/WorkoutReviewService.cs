using Marten;
using RunCoach.Api.Modules.Coaching.Conversation;
using Wolverine;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Default <see cref="IWorkoutReviewService"/> over Wolverine's durable local queue. Program.cs
/// configures the queue so one runner's reviews run in order.
/// </summary>
public sealed class WorkoutReviewService(IMessageBus bus, IDocumentStore store, TimeProvider timeProvider)
    : IWorkoutReviewService
{
    /// <inheritdoc />
    public async Task EnqueueAsync(Guid workoutLogId, Guid userId, ConfirmedLogReply? reply)
    {
        var tenantId = userId.ToString();

        await using (var session = store.LightweightSession(tenantId))
        {
            var previous = await session.LoadAsync<WorkoutReviewDocument>(workoutLogId).ConfigureAwait(false);
            if (previous is { Status: WorkoutReviewStatus.Reviewed })
            {
                return;
            }

            // Clear an earlier failure so the status reads pending while the new review runs.
            if (previous is { Status: WorkoutReviewStatus.Failed })
            {
                session.Delete(previous);
                await session.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        // The group keeps one runner's reviews in order. Each review reads the score left by the last.
        await bus.PublishAsync(
                new ReviewWorkout(workoutLogId, userId, timeProvider.GetUtcNow(), reply),
                new DeliveryOptions { TenantId = tenantId, GroupId = tenantId })
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<WorkoutReviewDto> GetAsync(Guid workoutLogId, Guid userId, CancellationToken ct)
    {
        await using var session = store.QuerySession(userId.ToString());
        var review = await session.LoadAsync<WorkoutReviewDocument>(workoutLogId, ct).ConfigureAwait(false);

        return new WorkoutReviewDto(
            workoutLogId,
            review?.Status ?? WorkoutReviewStatus.Pending);
    }
}
