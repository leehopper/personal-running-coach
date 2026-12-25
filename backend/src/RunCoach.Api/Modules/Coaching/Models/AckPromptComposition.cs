using System.Collections.Immutable;
using System.Linq;
using RunCoach.Api.Modules.Coaching.Sanitization;

namespace RunCoach.Api.Modules.Coaching.Models;

/// <summary>
/// The prompts for the acknowledgement after the runner confirms a workout.
/// </summary>
/// <param name="SystemPrompt">
/// The byte-stable coaching system prompt resolved from the active prompt version.
/// </param>
/// <param name="UserMessage">
/// The composed ack instruction: the deterministic logged-run facts, the adaptation outcome
/// cue, and the runner's note (when present, sanitized + spotlight-wrapped as data). The
/// instruction forbids inventing the specific plan change. The plan diff is authoritative.
/// </param>
/// <param name="Findings">
/// PII-free sanitization audit trail for the runner's note. Empty when there was no note or
/// nothing tripped.
/// </param>
public sealed record AckPromptComposition(
    string SystemPrompt,
    string UserMessage,
    ImmutableArray<SanitizationFinding> Findings)
{
    /// <summary>
    /// Gets a value indicating whether the sanitizer stripped any note content. Computed from
    /// <see cref="Findings"/> so it can never desynchronize from the audit trail.
    /// </summary>
    public bool Neutralized => Findings.Any(f => f.Stripped);
}
