using RunCoach.Api.Modules.Coaching.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;
using Wolverine;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Default <see cref="IConfirmedLogAcknowledger"/>. Uses a fixed reply when the review failed or
/// the model cannot write one.
/// </summary>
public sealed partial class ConfirmedLogAcknowledger(
    IWorkoutLogRepository workoutLogs,
    IContextAssembler contextAssembler,
    ICoachingLlm llm,
    IMessageBus bus,
    ILogger<ConfirmedLogAcknowledger> logger) : IConfirmedLogAcknowledger
{
    /// <inheritdoc />
    public async Task AcknowledgeAsync(
        Guid userId,
        Guid workoutLogId,
        ConfirmedLogReply reply,
        AdaptationResponseDto outcome,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reply);
        ArgumentNullException.ThrowIfNull(outcome);

        // Composing and saving are caught separately so the log names the step that failed.
        string content;
        try
        {
            content = await ComposeAsync(userId, workoutLogId, reply.Draft, outcome, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogAckCompositionFailed(logger, userId, ex);
            return;
        }

        // The receipt comes from the confirmed numbers, never from the model.
        var draft = reply.Draft;
        var loggedRun = new LoggedRunSummary(
            WorkoutLogId: workoutLogId,
            DistanceKm: WorkoutDraftUnitConverter.DistanceToMeters(draft.DistanceValue, draft.DistanceUnit) / 1000d,
            DurationSeconds: WorkoutDraftUnitConverter.DurationToSeconds(
                draft.DurationHours, draft.DurationMinutes, draft.DurationSeconds),
            OccurredOn: draft.OccurredOn,
            CompletionStatus: draft.CompletionStatus);

        try
        {
            // The turn id derives from the client message id, so a repeat appends nothing.
            await bus.InvokeForTenantAsync<ConversationTurnPostedResponse>(
                    userId.ToString(),
                    new PostCoachConversationTurn(userId, reply.ClientMessageId, content, IsErrored: false, LoggedRun: loggedRun),
                    ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogAckPersistenceFailed(logger, userId, ex);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The model could not write the reply to a confirmed log; posting the fixed reply instead.")]
    private static partial void LogAckGenerationFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Composing the reply to a confirmed log failed for user {UserId}; the log is saved without a reply.")]
    private static partial void LogAckCompositionFailed(ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Saving the reply to a confirmed log failed for user {UserId}; the log is saved without a reply.")]
    private static partial void LogAckPersistenceFailed(ILogger logger, Guid userId, Exception exception);

    private async Task<string> ComposeAsync(
        Guid userId,
        Guid workoutLogId,
        StructuredLogDraft draft,
        AdaptationResponseDto outcome,
        CancellationToken ct)
    {
        // The review already failed, so do not call the model again.
        if (outcome.Kind != AdaptationResponseKind.Adapted || outcome.AdaptationKind is not { } kind)
        {
            return ConversationAckScripts.SavedReviewRetrying;
        }

        var log = await workoutLogs.GetByIdAsync(userId, workoutLogId, ct).ConfigureAwait(false);
        try
        {
            var composition = await contextAssembler
                .ComposeForAckAsync(draft with { Notes = log?.Notes }, kind, ct)
                .ConfigureAwait(false);
            return await llm.GenerateAsync(composition.SystemPrompt, composition.UserMessage, ct).ConfigureAwait(false);
        }
        catch (CoachingLlmException ex)
        {
            LogAckGenerationFailed(logger, ex);
            return ConversationAckScripts.AckUnavailable;
        }
    }
}
