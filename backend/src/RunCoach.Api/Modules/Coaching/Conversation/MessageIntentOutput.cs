using System.ComponentModel;

namespace RunCoach.Api.Modules.Coaching.Conversation;

/// <summary>
/// The model returns an intent with a nullable workout draft. The
/// validator checks the draft is present exactly when the intent is
/// <c>WorkoutLog</c>.
/// </summary>
/// <remarks>
/// The schema cannot require a draft for one intent and forbid it for
/// all others, so the validator checks the draft after deserialization.
/// Use a fixed schema for classification. The SDK deprecates sampling controls.
/// </remarks>
public sealed record MessageIntentOutput
{
    /// <summary>
    /// Gets the resolved intent of the runner's message. The <see cref="WorkoutLog"/>
    /// slot is non-null exactly when this is <see cref="MessageIntent.WorkoutLog"/>.
    /// </summary>
    [Description("The intent of the runner's message: Question (asking something), WorkoutLog (describing a completed workout to log), or Ambiguous (unclear or under-specified — ask for confirmation). Populate the workout_log slot only for WorkoutLog.")]
    public required MessageIntent Intent { get; init; }

    /// <summary>
    /// Gets the extracted workout draft when <see cref="Intent"/> is
    /// <see cref="MessageIntent.WorkoutLog"/>; null otherwise.
    /// </summary>
    [Description("The extracted workout draft when the intent is WorkoutLog: actuals only (date, distance in meters, duration in seconds, completion status, optional note). Null for Question and Ambiguous. Only populate this if the date, distance, and duration are all clear from the message; otherwise classify as Ambiguous.")]
    public required StructuredLogDraft? WorkoutLog { get; init; }
}
