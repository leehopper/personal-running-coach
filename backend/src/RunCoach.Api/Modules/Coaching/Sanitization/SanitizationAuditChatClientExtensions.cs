using System;
using Microsoft.Extensions.AI;

namespace RunCoach.Api.Modules.Coaching.Sanitization;

/// <summary>
/// Wrap a chat client in the audit layer. Keep this overload for callers
/// that construct the chat pipeline directly.
/// </summary>
public static class SanitizationAuditChatClientExtensions
{
    /// <summary>
    /// Wraps <paramref name="innerClient"/> in a
    /// <see cref="SanitizationAuditChatClient"/>.
    /// </summary>
    /// <param name="innerClient">The chat client to wrap.</param>
    /// <returns>The wrapped client.</returns>
    public static IChatClient UseSanitizationAudit(this IChatClient innerClient)
    {
        ArgumentNullException.ThrowIfNull(innerClient);
        return new SanitizationAuditChatClient(innerClient);
    }
}
