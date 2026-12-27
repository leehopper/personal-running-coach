namespace RunCoach.Api.Modules.Training.Adaptation;

/// <summary>Where a saved workout's plan review stands. The numbers are stored and sent to clients.</summary>
public enum WorkoutReviewStatus
{
    /// <summary>No result yet.</summary>
    Pending = 0,

    /// <summary>The review finished. The plan may or may not have changed.</summary>
    Reviewed = 1,

    /// <summary>The review could not finish, so it did not change the plan.</summary>
    Failed = 2,
}
