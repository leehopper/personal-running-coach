namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// Returns adaptation and safety turns for the active plan, newest first. The list is empty
/// if the runner has no plan or no turns.
/// </summary>
/// <param name="Turns">The conversation turns, ordered newest-first.</param>
public sealed record ConversationTurnsResponseDto(
    IReadOnlyList<ConversationTurnDto> Turns)
{
    /// <summary>Gets the empty response, no turns to show.</summary>
    public static ConversationTurnsResponseDto Empty { get; } = new([]);
}
