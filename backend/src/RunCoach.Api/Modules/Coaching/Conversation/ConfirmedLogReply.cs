namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>What the coach needs to reply to a run confirmed in chat, once its review ends.</summary>
/// <param name="ClientMessageId">The confirmed card's message id. The reply's turn id derives from it.</param>
/// <param name="Draft">
/// The confirmed run, in the units the runner used. The note is left out because this record is
/// stored in the message queue. The reply reads the note from the saved log.
/// </param>
public sealed record ConfirmedLogReply(Guid ClientMessageId, StructuredLogDraft Draft)
{
    /// <summary>Builds a reply request from a confirmed draft, leaving out the runner's note.</summary>
    /// <param name="clientMessageId">The confirmed card's message id.</param>
    /// <param name="draft">The confirmed draft.</param>
    /// <returns>The reply request.</returns>
    public static ConfirmedLogReply Create(Guid clientMessageId, StructuredLogDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return new ConfirmedLogReply(clientMessageId, draft with { Notes = null });
    }
}
