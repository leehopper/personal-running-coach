namespace RunCoach.Api.Modules.Coaching.Conversation.Streaming;

/// <summary>
/// Save the runner's message before classifying it. Check safety before
/// choosing a streamed answer, confirmation, question or scripted reply.
/// The controller serializes the ordered frames as server-sent events.
/// </summary>
public interface IConversationStreamService
{
    /// <summary>Streams the coach's response to one runner message as ordered frames.</summary>
    /// <param name="userId">The authenticated runner (also the Marten tenant + conversation stream id).</param>
    /// <param name="message">The runner's raw free-text message (sanitized internally; never pre-sanitized by the caller).</param>
    /// <param name="clientMessageId">The client-generated message id keying the durable-first user turn.</param>
    /// <param name="ct">The request-aborted token; a client disconnect is surfaced as a clean abort, never a fault.</param>
    /// <returns>The ordered response frames (token / safety / card / error / done).</returns>
    IAsyncEnumerable<IConversationFrame> StreamReplyAsync(
        Guid userId, string message, Guid clientMessageId, CancellationToken ct);
}
