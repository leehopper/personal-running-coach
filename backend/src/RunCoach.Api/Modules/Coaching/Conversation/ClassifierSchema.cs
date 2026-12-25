using System.Text.Json;
using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Reuse the classifier schema across calls to keep the prompt prefix
/// and grammar cache keys stable.
/// </summary>
/// <remarks>
/// Generate the schema once and strip unsupported keywords before sending it to Anthropic.
/// </remarks>
public static class ClassifierSchema
{
    /// <summary>
    /// The byte-stable schema dictionary for <see cref="MessageIntentOutput"/>.
    /// Built exactly once at type-load via <see cref="BuildClassifierSchema"/>.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, JsonElement> Frozen = BuildClassifierSchema();

    /// <summary>
    /// Generates a fresh schema dictionary for <see cref="MessageIntentOutput"/>.
    /// Two consecutive calls return byte-equal payloads, so this is safe to call from tests
    /// for invariant assertions without affecting the cached <see cref="Frozen"/> instance.
    /// </summary>
    /// <returns>A sanitized, dictionary-shaped JSON schema for <see cref="MessageIntentOutput"/>.</returns>
    public static IReadOnlyDictionary<string, JsonElement> BuildClassifierSchema()
    {
        var schemaNode = JsonSchemaHelper.GenerateSchema<MessageIntentOutput>();
        return AnthropicSchemaSanitizer.ToDictionary(schemaNode);
    }
}
