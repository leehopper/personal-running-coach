using System.Globalization;
using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Modules.Training.Plan;

/// <summary>
/// Raised when the workouts still disagree with the weekly template after
/// all retries. This applies to week one during onboarding and to any week
/// during plan extension. The caller can abort the transaction before
/// appending events.
/// </summary>
public sealed class MesoMicroConsistencyRejectedException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="MesoMicroConsistencyRejectedException"/> class.</summary>
    /// <param name="violation">The meso/micro consistency violation that triggered the rejection.</param>
    /// <param name="weekIndex">The 1-based plan week whose micro workouts were rejected.</param>
    public MesoMicroConsistencyRejectedException(MesoMicroConsistencyViolation violation, int weekIndex)
        : base(string.Create(
            CultureInfo.InvariantCulture,
            $"Generated week-{weekIndex} workouts were rejected by meso/micro consistency validation: {violation}."))
    {
        Violation = violation;
        WeekIndex = weekIndex;
    }

    /// <summary>Gets the violation that triggered the rejection.</summary>
    public MesoMicroConsistencyViolation Violation { get; }

    /// <summary>Gets the 1-based plan week whose micro workouts were rejected.</summary>
    public int WeekIndex { get; }
}
