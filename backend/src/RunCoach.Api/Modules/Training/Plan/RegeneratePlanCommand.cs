using RunCoach.Api.Modules.Coaching.Models;

namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Requests a new plan stream through the Wolverine regeneration handler.
/// </summary>
/// <param name="UserId">The authenticated runner's id; doubles as the per-user
/// onboarding stream identity from which the handler reads the prior
/// <c>CurrentPlanId</c>.</param>
/// <param name="Intent">
/// Optional regeneration intent. The free-text payload was sanitized + delimiter-wrapped
/// by the controller via
/// <c>IPromptSanitizer.SanitizeAsync(rawFreeText, PromptSection.RegenerationIntentFreeText, ct)</c>
/// BEFORE the command was dispatched, so the handler and downstream context-assembler
/// hand the value through unchanged. Null when the runner did not supply an intent.
/// </param>
/// <param name="IdempotencyKey">
/// Client-generated idempotency key, typically <c>crypto.randomUUID()</c> the
/// frontend re-sends on retry. The handler's first action is to short-circuit
/// duplicate submissions via <see cref="Infrastructure.Idempotency.IIdempotencyStore.SeenAsync{TResponse}"/>.
/// </param>
public sealed record RegeneratePlanCommand(
    Guid UserId,
    RegenerationIntent? Intent,
    Guid IdempotencyKey);
