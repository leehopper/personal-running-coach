using System.Collections.Immutable;
using System.Linq;
using RunCoach.Api.Modules.Coaching.Sanitization;

namespace RunCoach.Api.Modules.Coaching.Models;

/// <summary>
/// The active coaching system prompt and the user message for a streamed reply.
/// </summary>
/// <param name="SystemPrompt">
/// The byte-stable coaching system prompt resolved from the active prompt version.
/// </param>
/// <param name="UserMessage">
/// The composed grounded context: the current plan summary, recent logged workouts
/// (newest-first, sanitized + spotlight-wrapped), recent interactive turns, and the
/// sanitized, spotlight-wrapped current runner message.
/// </param>
/// <param name="Findings">
/// PII-free sanitization audit trail for the current runner message. Empty when nothing tripped.
/// </param>
public sealed record ConversationPromptComposition(
    string SystemPrompt,
    string UserMessage,
    ImmutableArray<SanitizationFinding> Findings)
{
    /// <summary>
    /// Gets a value indicating whether the sanitizer stripped any content. Computed
    /// from <see cref="Findings"/> so it can never desynchronize from the audit trail.
    /// </summary>
    public bool Neutralized => Findings.Any(f => f.Stripped);
}
