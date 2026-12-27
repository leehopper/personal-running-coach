namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Wolverine command that evaluates a just-committed <c>WorkoutLog</c> for plan
/// adaptation. <see cref="ReviewWorkoutHandler"/> invokes it inline in the
/// background, after the EF create has committed. Handled by
/// <see cref="EvaluateAdaptationHandler"/>.
/// </summary>
/// <param name="WorkoutLogId">
/// The committed log to evaluate. Also the idempotency key: one adaptation
/// evaluation commits per log, ever.
/// </param>
/// <param name="UserId">The owning runner; scopes the log read so a forged id can never evaluate another user's log.</param>
public sealed record EvaluateAdaptationCommand(Guid WorkoutLogId, Guid UserId);
