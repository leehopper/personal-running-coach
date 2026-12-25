using RunCoach.Api.Modules.Training.Workouts;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Convert the confirmed draft into the same SI request as the log form.
/// The caller supplies the idempotency key and the server looks up the prescription.
/// </summary>
public static class StructuredLogDraftMapper
{
    /// <summary>
    /// Builds a <see cref="CreateWorkoutLogRequestDto"/> from a confirmed draft, converting
    /// the runner-stated units to SI via <see cref="WorkoutDraftUnitConverter"/>.
    /// </summary>
    /// <param name="draft">The confirmed workout draft.</param>
    /// <param name="idempotencyKey">The client-generated EF-row idempotency key for the create.</param>
    /// <returns>A create request carrying the SI-unit actuals; <c>Metrics</c>/<c>Splits</c> are null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="draft"/> is null.</exception>
    public static CreateWorkoutLogRequestDto ToCreateWorkoutLogRequest(StructuredLogDraft draft, Guid idempotencyKey)
    {
        ArgumentNullException.ThrowIfNull(draft);

        return new CreateWorkoutLogRequestDto(
            IdempotencyKey: idempotencyKey,
            OccurredOn: draft.OccurredOn,
            DistanceMeters: WorkoutDraftUnitConverter.DistanceToMeters(draft.DistanceValue, draft.DistanceUnit),
            DurationSeconds: WorkoutDraftUnitConverter.DurationToSeconds(
                draft.DurationHours, draft.DurationMinutes, draft.DurationSeconds),
            CompletionStatus: draft.CompletionStatus,
            Notes: draft.Notes,
            Metrics: null,
            Splits: null);
    }
}
