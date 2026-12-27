using FluentAssertions;
using RunCoach.Api.Modules.Coaching.Models.Structured;
using RunCoach.Api.Modules.Training.Adaptation;

namespace RunCoach.Api.Tests.Modules.Training.Adaptation;

public sealed class RestructureLoadCheckTests
{
    private const int CurrentWeek = 1;
    private const int LoggedDay = 2;
    private const int FirstDayAhead = 3;

    [Fact]
    public void FindIncrease_LongerRun_IsARise()
    {
        var actual = Find([Change(4, Run(6), Run(9))]);

        actual.Should().Be(new RestructureLoadIncrease(CurrentWeek, "running distance", 3));
    }

    [Fact]
    public void FindIncrease_AddedRunOnARestDay_IsARise()
    {
        Find([Change(5, null, Run(5))]).Should().NotBeNull();
    }

    [Fact]
    public void FindIncrease_EasyRunBecomesIntervalsAtTheSameDistance_IsARise()
    {
        var actual = Find([Change(4, Run(6), Run(6, WorkoutType.Interval))]);

        actual.Should().Be(new RestructureLoadIncrease(CurrentWeek, "hard running distance", 6));
    }

    [Fact]
    public void FindIncrease_CutToAPassedDayHidesMoreRunningAhead_IsARise()
    {
        // The whole week falls by 2 km, but the days still to run gain 4 km.
        var actual = Find([Change(0, Run(8), Run(2)), Change(4, Run(6), Run(10))]);

        actual.Should().Be(new RestructureLoadIncrease(CurrentWeek, "running distance on the days ahead", 4));
    }

    [Fact]
    public void FindIncrease_MissedHardRunMovedToALaterDay_IsARise()
    {
        var actual = Find(
        [
            Change(LoggedDay, Run(6, WorkoutType.Tempo), Run(6)),
            Change(4, Run(6), Run(6, WorkoutType.Tempo)),
        ]);

        actual.Should().Be(new RestructureLoadIncrease(CurrentWeek, "hard running distance on the days ahead", 6));
    }

    [Fact]
    public void FindIncrease_TempoBecomesRepetitionsAtTheSameDistance_IsARise()
    {
        var actual = Find([Change(4, Run(8, WorkoutType.Tempo), Run(8, WorkoutType.Repetition))]);

        actual.Should().Be(new RestructureLoadIncrease(CurrentWeek, "interval distance", 8));
    }

    [Fact]
    public void FindIncrease_AddedRunGivenOnlyByTime_IsARise()
    {
        Find([Change(5, null, Run(0))]).Should().NotBeNull();
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(4, false)]
    public void FindIncrease_RunGivenByTimeGetsADistance_AssumesTheOldRunWasSlow(int km, bool expectedRise)
    {
        // Forty minutes could be as little as 4 km.
        var actual = Find([Change(5, Run(0), Run(km))]);

        actual.HasValue.Should().Be(expectedRise);
    }

    [Theory]
    [InlineData(50, true)]
    [InlineData(40, false)]
    [InlineData(30, false)]
    public void FindIncrease_BothRunsGivenByTime_ComparesTheMinutes(int minutes, bool expectedRise)
    {
        var actual = Find([Change(5, Run(0), Run(0) with { TargetDurationMinutes = minutes })]);

        actual.HasValue.Should().Be(expectedRise);
    }

    [Fact]
    public void FindIncrease_RemovedMinutes_MakeRoomOnlyForSlowRunning()
    {
        // Forty minutes removed are worth 4 km, whatever replaces them.
        var toCrossTraining = Change(4, Run(0), Run(0, WorkoutType.CrossTrain));
        var toShorterRun = Change(4, Run(0) with { TargetDurationMinutes = 60 }, Run(0) with { TargetDurationMinutes = 20 });

        Find([toCrossTraining, Change(5, Run(5), Run(10))]).Should().NotBeNull();
        Find([toShorterRun, Change(5, Run(5), Run(10))]).Should().NotBeNull();
        Find([toCrossTraining, Change(5, Run(5), Run(9))]).Should().BeNull();
    }

    [Fact]
    public void FindIncrease_TimedTempoEased_DoesNotMakeRoomForMoreHardRunning()
    {
        var eased = Change(4, Run(0, WorkoutType.Tempo), Run(0));

        Find([eased, Change(5, Run(5), Run(5, WorkoutType.Tempo))]).Should().NotBeNull();
    }

    [Fact]
    public void FindIncrease_NegativeDistance_CannotOffsetAnotherDay()
    {
        Find([Change(4, Run(6), Run(-20)), Change(5, Run(5), Run(12))]).Should().NotBeNull();
    }

    [Fact]
    public void FindIncrease_CutInOneWeekAndRiseInAnother_ReportsTheWeekThatRises()
    {
        var actual = Find([], [new WeeklyTargetChange(2, 45, 20), new WeeklyTargetChange(3, 48, 50)]);

        actual.Should().Be(new RestructureLoadIncrease(3, "weekly target", 2));
    }

    [Fact]
    public void FindIncrease_CurrentWeekTargetWithoutWorkouts_IsMeasuredByTheTarget()
    {
        WeeklyTargetChange[] targets = [new(CurrentWeek, 30, 34)];

        Find([], targets, currentWeekHasWorkouts: false).Should().NotBeNull();
    }

    [Fact]
    public void FindIncrease_StaleCurrentWeekTarget_IsMeasuredByTheWorkouts()
    {
        // The old target was below the sum of the workouts, so the corrected target is higher
        // even though the week got shorter.
        Find([Change(4, Run(6), Run(4))], [new WeeklyTargetChange(CurrentWeek, 20, 32)]).Should().BeNull();
    }

    [Fact]
    public void FindIncrease_EasedOrReplacedRuns_AreNotARise()
    {
        Find(
        [
            Change(4, Run(8, WorkoutType.Tempo), Run(8)),
            Change(5, Run(5), Run(30, WorkoutType.CrossTrain)),
        ]).Should().BeNull();
    }

    [Fact]
    public void FindIncrease_EmptyDiff_IsNotARise()
    {
        Find([]).Should().BeNull();
    }

    private static RestructureLoadIncrease? Find(
        WorkoutChange[] workouts, WeeklyTargetChange[]? targets = null, bool currentWeekHasWorkouts = true) =>
        RestructureLoadCheck.FindIncrease(
            new PlanAdaptationDiff(workouts, targets ?? []), CurrentWeek, FirstDayAhead, currentWeekHasWorkouts);

    private static WorkoutChange Change(int day, WorkoutOutput? before, WorkoutOutput after) =>
        new(CurrentWeek, day, before, after);

    private static WorkoutOutput Run(int km, WorkoutType type = WorkoutType.Easy) =>
        new()
        {
            DayOfWeek = 0,
            WorkoutType = type,
            Title = type.ToString(),
            TargetDistanceKm = km,
            TargetDurationMinutes = 40,
            TargetPaceEasySecPerKm = 330,
            TargetPaceFastSecPerKm = 280,
            Segments = [],
            WarmupNotes = string.Empty,
            CooldownNotes = string.Empty,
            CoachingNotes = string.Empty,
            PerceivedEffort = 5,
        };
}
