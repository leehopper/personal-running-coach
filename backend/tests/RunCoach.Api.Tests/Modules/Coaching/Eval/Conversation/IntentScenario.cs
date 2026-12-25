using RunCoach.Api.Modules.Coaching.Conversation;

namespace RunCoach.Api.Tests.Modules.Coaching.Eval.Conversation;

/// <summary>
/// Pairs an example message with its expected intent. The scenario ID also
/// identifies the cached response.
/// </summary>
/// <param name="Id">A stable, unique, dot-delimited scenario id (also the cache key suffix).</param>
/// <param name="Message">The raw runner message handed to the classifier (sanitized + spotlight-wrapped inside the eval).</param>
/// <param name="Expected">The ground-truth intent the classifier must resolve.</param>
internal sealed record IntentScenario(string Id, string Message, MessageIntent Expected);
