using RunCoach.Api.Modules.Coaching.Conversation;

namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>
/// Background message that reviews a saved workout against the plan. It carries no runner text,
/// because Wolverine stores messages and logs them when a handler fails.
/// </summary>
/// <param name="WorkoutLogId">The saved log to review.</param>
/// <param name="UserId">The runner who owns the log. Also the message's tenant.</param>
/// <param name="RequestedAt">When the review was queued. A result stored later already covers this request.</param>
/// <param name="Reply">The chat reply to post after the review, or null for a run saved from the form.</param>
public sealed record ReviewWorkout(Guid WorkoutLogId, Guid UserId, DateTimeOffset RequestedAt, ConfirmedLogReply? Reply);
