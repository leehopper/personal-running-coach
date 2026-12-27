using System.Globalization;
using FluentAssertions;
using Marten;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using RunCoach.Api.Modules.Coaching.Conversation.Streaming;
using RunCoach.Api.Modules.Coaching.Models.Structured;
using RunCoach.Api.Modules.Coaching.Onboarding;
using RunCoach.Api.Modules.Coaching.Onboarding.Models;
using RunCoach.Api.Modules.Identity.Entities;
using RunCoach.Api.Modules.Settings;
using RunCoach.Api.Modules.Training.Plan;
using RunCoach.Api.Modules.Training.Plan.Models;
using RunCoach.Api.Modules.Training.Workouts;
using RunCoach.Api.Tests.Infrastructure;
using Wolverine;

namespace RunCoach.Api.Tests.Modules.Training.Plan;

/// <summary>
/// Generates plans for two runners at the same instant in different time zones. Runs the
/// production <see cref="PlanGenerationService"/> inside its Wolverine handler with a pinned
/// clock and a scripted model, so it also covers reading the zone in the handler's transaction.
/// </summary>
[Collection("Integration")]
[Trait("Category", "Integration")]
public sealed class RunnerTimeZoneIntegrationTests(RunCoachAppFactory factory)
    : DbBackedIntegrationTestBase(factory)
{
    public override async ValueTask DisposeAsync()
    {
        StubCoachingLlm.Reset();
        await Factory.Services.ResetAllMartenDataAsync();
        await base.DisposeAsync();
    }

    [Theory]

    // Sunday afternoon in Auckland is still Saturday evening in Los Angeles, a different training week.
    [InlineData(
        "2027-03-14T03:30:00Z",
        "Pacific/Auckland",
        "2027-03-14",
        "2027-03-14",
        "America/Los_Angeles",
        "2027-03-13",
        "2027-03-07")]

    // Both zones are five hours behind UTC in winter. A week after New York's clocks go forward
    // it is 00:30 on Sunday there and 23:30 on Saturday in Bogota.
    [InlineData(
        "2027-03-21T04:30:00Z",
        "America/New_York",
        "2027-03-21",
        "2027-03-21",
        "America/Bogota",
        "2027-03-20",
        "2027-03-14")]
    public async Task TwoRunners_SameInstant_EachGetTheirOwnTodayAndWeek(
        string utcNow,
        string zoneA,
        string todayA,
        string weekStartA,
        string zoneB,
        string todayB,
        string weekStartB)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture));
        using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IPlanGenerationService>();
            services.AddScoped<IPlanGenerationService, PlanGenerationService>();
        }));

        // Act
        var runnerA = await OnboardAsync(host.Services, zoneA, ct);
        var runnerB = await OnboardAsync(host.Services, zoneB, ct);

        // Assert
        runnerA.Should().Be((Date(todayA), Date(weekStartA), (int)Date(todayA).DayOfWeek));
        runnerB.Should().Be((Date(todayB), Date(weekStartB), (int)Date(todayB).DayOfWeek));
    }

    private static DateOnly Date(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// Onboards a runner, regenerates their plan and returns their "today" as the coach chat sees it, the first day of
    /// their plan, and the weekday of the planned workout that a run logged today matches.
    /// </summary>
    private static async Task<(DateOnly Today, DateOnly PlanStart, int? MatchedDay)> OnboardAsync(
        IServiceProvider services, string timeZone, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;

        var email = $"time-zone-{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser { Email = email, UserName = email };
        (await provider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user))
            .Succeeded.Should().BeTrue();
        await provider.GetRequiredService<IUserSettingsService>().SetTimeZoneAsync(user.Id, timeZone, ct);

        var outputs = new Queue<object>([BuildMacro(), .. Enumerable.Range(1, 4).Select(BuildMeso), BuildMicro()]);
        StubCoachingLlm.UseStructuredBehavior(outputs.Dequeue);
        var onboarded = await provider.GetRequiredService<IMessageBus>()
            .InvokeForTenantAsync<SubmitStructuredAnswersResult>(user.Id.ToString(), BuildAnswers(user.Id), ct);
        var onboardingStart = await LoadPlanStartAsync(services, user.Id, onboarded.PlanId!.Value, ct);

        outputs = new Queue<object>([BuildMacro(), .. Enumerable.Range(1, 4).Select(BuildMeso), BuildMicro()]);
        StubCoachingLlm.UseStructuredBehavior(outputs.Dequeue);
        var regenerated = await provider.GetRequiredService<IMessageBus>()
            .InvokeForTenantAsync<RegeneratePlanResponse>(
                user.Id.ToString(), new RegeneratePlanCommand(user.Id, Intent: null, Guid.NewGuid()), ct);
        var regeneratedStart = await LoadPlanStartAsync(services, user.Id, regenerated.PlanId, ct);
        regeneratedStart.Should().Be(onboardingStart, because: "both plans were made on the same day");

        var today = await provider.GetRequiredService<IConversationContextLoader>().GetTodayAsync(user.Id, ct);
        var match = await provider.GetRequiredService<IWorkoutLogService>()
            .ResolveCandidatePrescriptionAsync(user.Id, today, ct);
        return (today, regeneratedStart, match?.DayOfWeek);
    }

    private static async Task<DateOnly> LoadPlanStartAsync(
        IServiceProvider services, Guid userId, Guid planId, CancellationToken ct)
    {
        await using var session = services.GetRequiredService<IDocumentStore>().LightweightSession(userId.ToString());
        var plan = await session.LoadAsync<PlanProjectionDto>(planId, ct);
        return plan!.PlanStartDate;
    }

    private static SubmitStructuredAnswers BuildAnswers(Guid userId) => new(
        userId,
        Guid.NewGuid(),
        new PrimaryGoalAnswer { Goal = PrimaryGoal.GeneralFitness, Description = "Stay healthy" },
        TargetEvent: null,
        new CurrentFitnessAnswer
        {
            TypicalWeeklyKm = 30,
            LongestRecentRunKm = 12,
            RecentRaceDistanceKm = null,
            RecentRaceTimeIso = null,
            Description = string.Empty,
        },
        new WeeklyScheduleAnswer
        {
            MaxRunDaysPerWeek = 7,
            TypicalSessionMinutes = 45,
            Monday = true,
            Tuesday = true,
            Wednesday = true,
            Thursday = true,
            Friday = true,
            Saturday = true,
            Sunday = true,
            Description = string.Empty,
        },
        new InjuryHistoryAnswer
        {
            HasActiveInjury = false,
            ActiveInjuryDescription = string.Empty,
            PastInjurySummary = string.Empty,
        },
        new PreferencesAnswer
        {
            PreferredUnits = PreferredUnits.Kilometers,
            PreferTrail = false,
            ComfortableWithIntensity = true,
            Description = string.Empty,
        },
        Narrative: string.Empty);

    private static MacroPlanOutput BuildMacro() => new()
    {
        TotalWeeks = 12,
        GoalDescription = "General fitness",
        Phases =
        [
            new PlanPhaseOutput
            {
                PhaseType = PhaseType.Base,
                Weeks = 12,
                WeeklyDistanceStartKm = 30,
                WeeklyDistanceEndKm = 40,
                IntensityDistribution = "80/20",
                AllowedWorkoutTypes = [WorkoutType.Easy],
                TargetPaceEasySecPerKm = 360,
                TargetPaceFastSecPerKm = 300,
                Notes = string.Empty,
                IncludesDeload = false,
            },
        ],
        Rationale = string.Empty,
        Warnings = string.Empty,
    };

    private static MesoWeekOutput BuildMeso(int weekNumber)
    {
        var run = new MesoDaySlotOutput
        {
            SlotType = DaySlotType.Run,
            WorkoutType = WorkoutType.Easy,
            Notes = string.Empty,
        };

        return new MesoWeekOutput
        {
            WeekNumber = weekNumber,
            PhaseType = PhaseType.Base,
            WeeklyTargetKm = 35,
            IsDeloadWeek = false,
            Sunday = run,
            Monday = run,
            Tuesday = run,
            Wednesday = run,
            Thursday = run,
            Friday = run,
            Saturday = run,
            WeekSummary = $"Week {weekNumber}",
        };
    }

    private static MicroWorkoutListOutput BuildMicro() => new()
    {
        Workouts = [.. Enumerable.Range(0, 7).Select(day => new WorkoutOutput
        {
            DayOfWeek = day,
            WorkoutType = WorkoutType.Easy,
            Title = "Easy run",
            TargetDistanceKm = 5,
            TargetDurationMinutes = 30,
            TargetPaceEasySecPerKm = 360,
            TargetPaceFastSecPerKm = 360,
            Segments = [],
            WarmupNotes = string.Empty,
            CooldownNotes = string.Empty,
            CoachingNotes = string.Empty,
            PerceivedEffort = 3,
        })],
    };
}
