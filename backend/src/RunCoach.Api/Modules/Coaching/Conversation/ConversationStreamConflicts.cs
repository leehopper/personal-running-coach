using JasperFx.Events;
using Wolverine.ErrorHandling;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Retry rule for handlers that append to a runner's conversation stream. A background reply can
/// be saved at the same moment as a chat message, and the append that loses must run again.
/// </summary>
internal static class ConversationStreamConflicts
{
    /// <summary>Attempts after the first one.</summary>
    internal const int MaxRetries = 3;

    /// <summary>Adds the rule to one handler's chain.</summary>
    /// <param name="policies">The chain, or a substitute in tests.</param>
    internal static void Retry(IWithFailurePolicies policies)
    {
        ArgumentNullException.ThrowIfNull(policies);

        policies.OnException<EventStreamUnexpectedMaxEventIdException>()
            .RetryTimes(MaxRetries)
            .Then.MoveToErrorQueue();
    }
}
