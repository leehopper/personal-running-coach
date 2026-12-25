namespace RunCoach.Api.Modules.Coaching.Onboarding;

/// <summary>
/// Links the runner to a plan. The onboarding handler appends this event
/// after staging the first plan. Regeneration appends it again so the
/// projection updates the runner's current plan ID.
/// </summary>
/// <param name="UserId">The authenticated user's id.</param>
/// <param name="PlanId">The newly generated plan's id.</param>
public sealed record PlanLinkedToUser(
    Guid UserId,
    Guid PlanId);
