using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RunCoach.Api.Modules.Training.Adaptation;
using RunCoach.Api.Modules.Training.Workouts;

namespace RunCoach.Api.Tests.Modules.Training.Workouts;

/// <summary>
/// Unit tests for how <see cref="WorkoutLogsController"/> hands a saved log to
/// <see cref="IWorkoutReviewService"/> and reads the result back.
/// </summary>
public class WorkoutLogsControllerTests
{
    [Fact]
    public async Task CreateLog_QueuesTheReview_AfterCreateCommits()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var workoutLogId = Guid.NewGuid();
        var (controller, service, reviews) = CreateController(userId, workoutLogId);
        var request = ValidRequest();
        var ct = TestContext.Current.CancellationToken;

        // Act
        await controller.CreateLog(request, ct);

        // Assert
        Received.InOrder(() =>
        {
            service.CreateAsync(userId, request, Arg.Any<CancellationToken>());
            reviews.EnqueueAsync(workoutLogId, userId, null);
        });
    }

    [Fact]
    public async Task CreateLog_Saved_QueuesTheReview_AndReturnsTheLogId()
    {
        // Arrange. The service may return an existing id for a repeated key. The controller
        // queues either way, so a log saved without a queued review still gets one.
        var userId = Guid.NewGuid();
        var workoutLogId = Guid.NewGuid();
        var (controller, _, reviews) = CreateController(userId, workoutLogId);

        // Act
        var actual = await controller.CreateLog(ValidRequest(), TestContext.Current.CancellationToken);

        // Assert
        var created = actual.Should().BeOfType<CreatedResult>().Subject;
        created.StatusCode.Should().Be(StatusCodes.Status201Created);
        created.Location.Should().Be($"/api/v1/workouts/logs/{workoutLogId}");
        created.Value.Should().Be(new CreateWorkoutLogResponseDto(workoutLogId));
        await reviews.Received(1).EnqueueAsync(workoutLogId, userId, null);
    }

    [Fact]
    public async Task GetReview_LogNotOwnedByTheRunner_Returns404_WithoutReadingTheReview()
    {
        // Arrange. The substitute repository returns null, as it does for another runner's log.
        var (controller, _, reviews) = CreateController(Guid.NewGuid(), Guid.NewGuid());

        // Act
        var actual = await controller.GetReview(Guid.NewGuid(), TestContext.Current.CancellationToken);

        // Assert
        actual.Should().BeOfType<NotFoundResult>();
        reviews.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task CreateLog_InvalidLog_Returns400AndQueuesNothing()
    {
        // Arrange. A domain-invariant rejection means nothing committed, so no
        // review may be queued.
        var userId = Guid.NewGuid();
        var (controller, service, reviews) = CreateController(userId, Guid.NewGuid());
        service.CreateAsync(Arg.Any<Guid>(), Arg.Any<CreateWorkoutLogRequestDto>(), Arg.Any<CancellationToken>())
            .Returns<Task<Guid>>(_ => throw new ArgumentException("Distance must be non-negative."));
        var ct = TestContext.Current.CancellationToken;

        // Act
        var actual = await controller.CreateLog(ValidRequest(), ct);

        // Assert
        actual.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        reviews.ReceivedCalls().Should().BeEmpty();
    }

    private static CreateWorkoutLogRequestDto ValidRequest() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            OccurredOn: new DateOnly(2026, 6, 8),
            DistanceMeters: 10_000,
            DurationSeconds: 3_600,
            CompletionStatus: CompletionStatus.Complete,
            Notes: null,
            Metrics: null,
            Splits: null);

    private static (WorkoutLogsController Controller, IWorkoutLogService Service, IWorkoutReviewService Reviews) CreateController(
        Guid userId,
        Guid workoutLogId)
    {
        var service = Substitute.For<IWorkoutLogService>();
        service.CreateAsync(Arg.Any<Guid>(), Arg.Any<CreateWorkoutLogRequestDto>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(workoutLogId));

        var logs = Substitute.For<IWorkoutLogRepository>();
        logs.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<WorkoutLog?>(null));
        var reviews = Substitute.For<IWorkoutReviewService>();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
            authenticationType: "TestAuth"));

        var controller = new WorkoutLogsController(
            service, logs, reviews, NullLogger<WorkoutLogsController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
            ProblemDetailsFactory = StubProblemDetailsFactory(),
        };

        return (controller, service, reviews);
    }

    private static ProblemDetailsFactory StubProblemDetailsFactory()
    {
        // ControllerBase.Problem resolves a ProblemDetailsFactory; outside a real
        // host none is registered, so the 400 path gets a minimal pass-through stub.
        var factory = Substitute.For<ProblemDetailsFactory>();
        factory.CreateProblemDetails(
                Arg.Any<HttpContext>(),
                Arg.Any<int?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>())
            .Returns(ci => new ProblemDetails
            {
                Status = ci.ArgAt<int?>(1),
                Title = ci.ArgAt<string?>(2),
                Type = ci.ArgAt<string?>(3),
                Detail = ci.ArgAt<string?>(4),
                Instance = ci.ArgAt<string?>(5),
            });
        return factory;
    }
}
