namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Uses fixed replies when the service cannot generate an acknowledgement. These messages
/// bypass the model and its prose checks.
/// </summary>
public static class ConversationAckScripts
{
    /// <summary>
    /// The log was saved. The review failed or another request finished first.
    /// Confirming again replays the same result.
    /// </summary>
    public const string SavedReviewRetrying =
        "Saved your run. I couldn't finish reviewing it against your plan just now. Check your plan again in a moment.";

    /// <summary>
    /// Send this reply if the plan update succeeds but the acknowledgement fails.
    /// </summary>
    public const string AckUnavailable =
        "Logged your run. Your plan's updated — take a look.";
}
