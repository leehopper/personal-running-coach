using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.IdentityModel.JsonWebTokens;
using RunCoach.Api.Infrastructure;
using RunCoach.Api.Modules.Training.Adaptation;

namespace RunCoach.Api.Modules.Training.Workouts;

/// <summary>
/// All routes require authentication. Changes also need an antiforgery token.
/// The history query reads data via POST and needs no antiforgery token.
/// </summary>
[ApiController]
[Route("api/v1/workouts/logs")]
[Authorize(Policy = AuthPolicies.CookieOrBearer)]
public sealed partial class WorkoutLogsController(
    IWorkoutLogService service,
    IWorkoutLogRepository workoutLogs,
    IWorkoutReviewService reviews,
    ILogger<WorkoutLogsController> logger) : ControllerBase
{
    private const string MissingUserType = "https://runcoach.app/problems/missing-user-claim";
    private const string InvalidLogType = "https://runcoach.app/problems/invalid-workout-log";
    private const string InvalidIdempotencyKeyType = "https://runcoach.app/problems/invalid-idempotency-key";
    private const string InvalidCursorType = "https://runcoach.app/problems/invalid-cursor";

    /// <summary>
    /// POST /api/v1/workouts/logs, save a workout with the prescription the server
    /// resolves for its date, then queue its plan review. The response does not wait for
    /// the review. A repeated idempotency key returns the original log id.
    /// </summary>
    /// <remarks>
    /// The save commits before the review is queued. If the process stops between the two,
    /// the client never sees a response and retries with the same key. The retry finds the
    /// saved log and queues the review again.
    /// </remarks>
    /// <param name="request">The create-workout-log request body.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>201 Created with the log id; 400 on an invalid request.</returns>
    [HttpPost]
    [RequireAntiforgeryToken]
    [ProducesResponseType(typeof(CreateWorkoutLogResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateLog(
        [FromBody] CreateWorkoutLogRequestDto request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryGetUserId(out var userId))
        {
            LogCreateRejectedMissingUser(logger);
            return MissingUserClaim();
        }

        if (request.IdempotencyKey == Guid.Empty)
        {
            // JsonRequired enforces presence, not a non-default value. An all-zeros
            // key would share one (UserId, Guid.Empty) index slot across every
            // request, so a second distinct run would be swallowed as a replay.
            // Reject it at the boundary, mirroring PlanRenderingController.Regenerate.
            LogCreateRejectedEmptyKey(logger, userId);
            return Problem(
                type: InvalidIdempotencyKeyType,
                title: "Invalid idempotency key",
                detail: "The supplied idempotencyKey must be a non-empty UUID.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        Guid workoutLogId;
        try
        {
            workoutLogId = await service.CreateAsync(userId, request, ct);
        }
        catch (ArgumentException ex)
        {
            // Domain-invariant violations from value-object construction (negative
            // distance/duration, invalid split) surface as a 400 ProblemDetails
            // rather than an unhandled 500. Scoped to the create only, once the
            // log has committed, nothing after it may 400 the request.
            LogCreateRejectedInvalid(logger, userId, request.IdempotencyKey, ex);
            return Problem(
                type: InvalidLogType,
                title: "The workout log request is invalid.",
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }

        // Also on a replay, so a log saved without a queued review still gets one.
        await reviews.EnqueueAsync(workoutLogId, userId, reply: null);

        return Created(
            $"/api/v1/workouts/logs/{workoutLogId}",
            new CreateWorkoutLogResponseDto(workoutLogId));
    }

    /// <summary>
    /// GET /api/v1/workouts/logs/{workoutLogId}/review, how the plan review of a saved
    /// workout stands. Clients poll it after a save and reload the plan and conversation
    /// once it is no longer pending.
    /// </summary>
    /// <param name="workoutLogId">The saved log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the status; 404 when the runner has no such log; 401 when unauthenticated.</returns>
    [HttpGet("{workoutLogId:guid}/review")]
    [ProducesResponseType(typeof(WorkoutReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReview(Guid workoutLogId, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
        {
            LogGetReviewRejectedMissingUser(logger);
            return MissingUserClaim();
        }

        if (await workoutLogs.GetByIdAsync(userId, workoutLogId, ct) is null)
        {
            return NotFound();
        }

        return Ok(await reviews.GetAsync(workoutLogId, userId, ct));
    }

    /// <summary>
    /// POST /api/v1/workouts/logs/query, one newest-first keyset page of the
    /// authenticated runner's logs. A read, not a
    /// mutation: authenticated but no antiforgery token. Sort, paging, and
    /// the page-size limit all execute as a single SQL query; the response carries
    /// an opaque <c>nextCursor</c> for the next (older) page, or null when last.
    /// </summary>
    /// <param name="request">The query body: optional page size and opaque cursor.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the page; 400 on a malformed cursor; 401 when unauthenticated.</returns>
    [HttpPost("query")]
    [ProducesResponseType(typeof(QueryWorkoutLogsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> QueryLogs(
        [FromBody] QueryWorkoutLogsRequestDto request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TryGetUserId(out var userId))
        {
            LogQueryRejectedMissingUser(logger);
            return MissingUserClaim();
        }

        WorkoutLogCursor? cursor = null;
        if (!string.IsNullOrEmpty(request.Cursor))
        {
            if (!WorkoutLogCursorCodec.TryDecode(request.Cursor, out var decoded))
            {
                // A malformed cursor is client input, reject it at the boundary
                // rather than paging from a corrupted anchor, mirroring the
                // empty-idempotency-key guard on the create path.
                LogQueryRejectedInvalidCursor(logger, userId);
                return Problem(
                    type: InvalidCursorType,
                    title: "Invalid cursor",
                    detail: "The supplied cursor is malformed; omit it to start from the most recent log.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            cursor = decoded;
        }

        var page = await service.QueryAsync(userId, cursor, request.Limit, ct);
        return Ok(page);
    }

    /// <summary>
    /// GET /api/v1/workouts/logs/prescribed, the prescription the runner's active
    /// plan schedules for a given date, resolved via the same server-authoritative
    /// path the create flow uses. A read: authenticated but no antiforgery token,
    /// mirroring <see cref="QueryLogs"/>.
    /// </summary>
    /// <param name="date">The date to resolve a prescription for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the prescribed workout, or 200 with a <c>null</c> body when the date
    /// resolves to no prescription (off-plan, rest day, no active plan, or a
    /// malformed stored prescription), the same absence-as-200 convention
    /// <c>ConversationController.GetTurns</c> uses, never a 404; 400 when
    /// <paramref name="date"/> is omitted or malformed ([ApiController]'s automatic
    /// model-state validation, triggered by <see cref="BindRequiredAttribute"/>);
    /// 401 when unauthenticated.
    /// </returns>
    [HttpGet("prescribed")]
    [ProducesResponseType(typeof(PrescribedWorkoutDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPrescribed([FromQuery][BindRequired] DateOnly date, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
        {
            LogGetPrescribedRejectedMissingUser(logger);
            return MissingUserClaim();
        }

        var snapshot = await service.ResolveCandidatePrescriptionAsync(userId, date, ct);

        // JsonResult, not Ok(...): ObjectResult's content-negotiation path selects
        // the framework-registered HttpNoContentOutputFormatter for a null Value,
        // which silently rewrites this into a 204 with an empty body instead of
        // the documented 200-with-literal-null contract. JsonResult serializes
        // Value directly, bypassing that formatter-selection step entirely, so a
        // null snapshot still round-trips as a literal JSON `null` at 200.
        return new JsonResult(PrescribedWorkoutDto.FromSnapshot(snapshot));
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Workout log create rejected: authenticated user id claim was missing or malformed.")]
    private static partial void LogCreateRejectedMissingUser(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Workout log create rejected for user {UserId}: idempotency key was an empty UUID.")]
    private static partial void LogCreateRejectedEmptyKey(ILogger logger, Guid userId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Workout log create rejected as invalid for user {UserId} with idempotency key {IdempotencyKey}.")]
    private static partial void LogCreateRejectedInvalid(
        ILogger logger, Guid userId, Guid idempotencyKey, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Workout log query rejected: authenticated user id claim was missing or malformed.")]
    private static partial void LogQueryRejectedMissingUser(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Workout log query rejected for user {UserId}: the supplied cursor was malformed.")]
    private static partial void LogQueryRejectedInvalidCursor(ILogger logger, Guid userId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Prescribed-workout lookup rejected: authenticated user id claim was missing or malformed.")]
    private static partial void LogGetPrescribedRejectedMissingUser(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Workout review lookup rejected: authenticated user id claim was missing or malformed.")]
    private static partial void LogGetReviewRejectedMissingUser(ILogger logger);

    private bool TryGetUserId(out Guid userId)
    {
        // Cookie auth writes ClaimTypes.NameIdentifier; raw JWTs carry the subject
        // as `sub`. Program.cs disables inbound claim mapping (see AuthController).
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrEmpty(raw) || !Guid.TryParse(raw, out userId))
        {
            userId = Guid.Empty;
            return false;
        }

        return true;
    }

    private ObjectResult MissingUserClaim() =>
        Problem(
            type: MissingUserType,
            title: "Authenticated user id was missing or malformed.",
            statusCode: StatusCodes.Status401Unauthorized);
}
