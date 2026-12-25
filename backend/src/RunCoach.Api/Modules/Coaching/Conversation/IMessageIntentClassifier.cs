namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Classifies each message using the intent model and a fixed schema.
/// Checks that only workout reports contain a draft.
/// </summary>
public interface IMessageIntentClassifier
{
    /// <summary>
    /// Classifies the runner's message.
    /// </summary>
    /// <param name="today">The runner's app-local date, for resolving relative dates in a logged workout.</param>
    /// <param name="userMessage">The runner's RAW chat message (sanitized inside the assembler).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The validated intent. A structurally-invalid LLM union is coerced to
    /// <see cref="MessageIntent.Ambiguous"/> (bias-to-ask, never guess). LLM call
    /// failures surface as the <see cref="CoachingLlmException"/> hierarchy for the
    /// caller to translate into an error frame.
    /// </returns>
    Task<MessageIntentOutput> ClassifyAsync(DateOnly today, string userMessage, CancellationToken ct);
}
