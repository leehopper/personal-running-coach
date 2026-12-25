namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Event recorded when the coach's reply to an interactive turn completes. Appended to the user-scoped <c>Conversation</c> stream as the
/// <b>second</b> of two separate idempotent writes, the user turn is durable first
/// (<see cref="UserMessagePosted"/>), the coach turn appends only once the stream
/// finishes. The co-transactional <c>IIdempotencyStore</c> + single-Wolverine-
/// <c>SaveChanges</c> model cannot span a multi-second stream, so these are two
/// writes, not one transaction.
/// </summary>
/// <param name="UserId">The runner's user id, also the <c>Conversation</c> stream id.</param>
/// <param name="TurnId">
/// The <b>server-derived</b> turn id, deterministic from the user turn's client
/// message id (see <see cref="ConversationTurnId.DeriveCoachTurnId"/>). Doubles as
/// the idempotency key for the coach-turn write: a duplicate completion for the same
/// user turn re-derives the same id and short-circuits, so the coach turn is never
/// appended twice.
/// </param>
/// <param name="Content">The full reply. Leave this empty on failure so partial advice never appears complete.</param>
/// <param name="IsErrored">
/// <see langword="true"/> for an errored-turn marker (the stream failed mid-flight);
/// <see langword="false"/> for a normal, complete reply.
/// </param>
/// <param name="LoggedRun">
/// The structured actuals of a confirmed conversational log, set only
/// on the confirm-ack turn; <see langword="null"/> for every other coach turn (a streamed
/// reply, a scripted safety referral, or an errored marker). Additive-nullable: existing
/// persisted events hydrate <see langword="null"/> on replay, no upcaster.
/// </param>
public sealed record CoachMessagePosted(
    Guid UserId,
    Guid TurnId,
    string Content,
    bool IsErrored,
    LoggedRunSummary? LoggedRun);
