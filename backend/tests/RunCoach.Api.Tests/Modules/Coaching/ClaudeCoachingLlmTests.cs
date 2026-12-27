using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Anthropic.Services;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RunCoach.Api.Modules.Coaching;
using RunCoach.Api.Modules.Coaching.Models.Structured;

namespace RunCoach.Api.Tests.Modules.Coaching;

public class ClaudeCoachingLlmTests
{
    private static readonly string[] RequiredCustomFields = ["custom"];

    private static readonly CoachingLlmSettings DefaultSettings = new()
    {
        ApiKey = "sk-test-key-for-unit-tests",
        ModelId = "claude-sonnet-4-5-20250514",
        MaxTokens = 4096,
        MaxRetries = 3,
        TimeoutSeconds = 120,
    };

    private readonly IAnthropicClient _mockClient = Substitute.For<IAnthropicClient>();
    private readonly IMessageService _mockMessages = Substitute.For<IMessageService>();
    private readonly ILogger<ClaudeCoachingLlm> _logger = NullLogger<ClaudeCoachingLlm>.Instance;

    public ClaudeCoachingLlmTests()
    {
        _mockClient.Messages.Returns(_mockMessages);
    }

    [Fact]
    public async Task GenerateAsync_SendsCorrectParams_ToAnthropicClient()
    {
        // Arrange
        var expectedSystemPrompt = "You are a running coach.";
        var expectedUserMessage = "Generate a plan for Sam.";
        var expectedResponse = "Here is your training plan.";

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse(expectedResponse);
            });

        var sut = CreateSut();

        // Act
        await sut.GenerateAsync(expectedSystemPrompt, expectedUserMessage, TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        capturedParams.Model.ToString().Should().Contain(DefaultSettings.ModelId);
        capturedParams.MaxTokens.Should().Be(DefaultSettings.MaxTokens);
    }

    [Fact]
    public async Task GenerateAsync_ReturnsTextContent_FromSingleTextBlock()
    {
        // Arrange
        var expectedText = "Here is your training plan with phases and workouts.";
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(expectedText));

        var sut = CreateSut();

        // Act
        var actualText = await sut.GenerateAsync("system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actualText.Should().Be(expectedText);
    }

    [Fact]
    public async Task GenerateAsync_ConcatenatesText_FromMultipleTextBlocks()
    {
        // Arrange
        var response = BuildMultiTextResponse("Part 1. ", "Part 2.");
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(response);

        var sut = CreateSut();

        // Act
        var actualText = await sut.GenerateAsync("system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actualText.Should().Be("Part 1. Part 2.");
    }

    [Fact]
    public async Task GenerateAsync_ReturnsEmpty_WhenNoContentBlocks()
    {
        // Arrange
        var response = BuildEmptyResponse();
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(response);

        var sut = CreateSut();

        // Act
        var actualText = await sut.GenerateAsync("system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actualText.Should().BeEmpty();
    }

    [Fact]
    public async Task GenerateAsync_PropagatesCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns<Message>(callInfo =>
            {
                callInfo.ArgAt<CancellationToken>(1).ThrowIfCancellationRequested();
                return BuildTextResponse("should not reach");
            });

        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateAsync("system", "user", cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GenerateAsync_ThrowsArgumentException_WhenSystemPromptIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateAsync(string.Empty, "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("systemPrompt");
    }

    [Fact]
    public async Task GenerateAsync_ThrowsArgumentException_WhenSystemPromptIsWhitespace()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateAsync("   ", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("systemPrompt");
    }

    [Fact]
    public async Task GenerateAsync_ThrowsArgumentException_WhenUserMessageIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateAsync("system", string.Empty, TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("userMessage");
    }

    [Fact]
    public async Task GenerateAsync_ThrowsArgumentException_WhenUserMessageIsNull()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateAsync("system", null!, TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("userMessage");
    }

    [Fact]
    public async Task EveryCall_WithNoApiKey_FailsPermanently_WithoutSendingARequest()
    {
        // Arrange. The adapter must construct without a key, because controllers that inject it
        // also serve pages that never call the model.
        var ct = TestContext.Current.CancellationToken;
        var sut = new ClaudeCoachingLlm(
            _mockClient, DefaultSettings with { ApiKey = " " }, _logger);

        // Act
        var text = () => sut.GenerateAsync("system", "user", ct);
        var structured = () => sut.GenerateStructuredAsync<MacroPlanOutput>("system", "user", ct);
        var stream = async () =>
        {
            await foreach (var chunk in sut.StreamAsync("system", "user", ct))
            {
                chunk.Should().BeNull(because: "nothing may stream without a key");
            }
        };

        // Assert
        (await text.Should().ThrowAsync<PermanentCoachingLlmException>()).WithMessage("*isn't set up yet*");
        await structured.Should().ThrowAsync<PermanentCoachingLlmException>();
        await stream.Should().ThrowAsync<PermanentCoachingLlmException>();
        _mockMessages.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void Constructor_WithNoApiKey_DoesNotThrow()
    {
        // Arrange
        var options = Options.Create(DefaultSettings with { ApiKey = string.Empty });

        // Act
        var act = () =>
        {
            using var sut = new ClaudeCoachingLlm(options, _logger);
        };

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Constructor_ThrowsInvalidOperationException_WhenModelIdIsMissing()
    {
        // Arrange
        var settingsWithNoModel = new CoachingLlmSettings
        {
            ApiKey = "sk-test-key",
            ModelId = string.Empty,
        };
        var options = Options.Create(settingsWithNoModel);

        // Act & Assert
        var act = () => new ClaudeCoachingLlm(options, _logger);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*model ID*not configured*");
    }

    [Fact]
    public void Constructor_ThrowsInvalidOperationException_WhenClassifierModelIdIsMissing()
    {
        // Arrange. Fail fast at startup rather than silently routing classifier traffic
        // to the default coaching model when the binding is blanked out.
        var settingsWithNoClassifierModel = new CoachingLlmSettings
        {
            ApiKey = "sk-test-key",
            ModelId = "claude-sonnet-4-6",
            ClassifierModelId = string.Empty,
        };
        var options = Options.Create(settingsWithNoClassifierModel);

        // Act & Assert
        var act = () => new ClaudeCoachingLlm(options, _logger);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*classifier model ID*not configured*");
    }

    [Fact]
    public void Constructor_Succeeds_WithValidSettings()
    {
        // Arrange
        var options = Options.Create(DefaultSettings);

        // Act
        var sut = new ClaudeCoachingLlm(options, _logger);

        // Assert
        sut.Should().NotBeNull();
    }

    [Fact]
    public void DefaultSettings_HaveExpectedValues()
    {
        // Arrange & Act
        var settings = new CoachingLlmSettings();

        // Assert
        settings.ApiKey.Should().BeEmpty();
        settings.ModelId.Should().Be("claude-sonnet-4-6");
        settings.MaxTokens.Should().Be(8192);
        settings.MaxRetries.Should().Be(2, "The SDK default of MaxRetries=2 means up to 3 attempts");
        settings.TimeoutSeconds.Should().Be(120);
    }

    [Fact]
    public void SectionName_IsAnthropic()
    {
        // Assert
        CoachingLlmSettings.SectionName.Should().Be("Anthropic");
    }

    [Fact]
    public async Task GenerateAsync_UsesModelIdFromSettings()
    {
        // Arrange
        var customSettings = DefaultSettings with { ModelId = "claude-opus-4-20250514" };
        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse("response");
            });

        var sut = new ClaudeCoachingLlm(_mockClient, customSettings, _logger);

        // Act
        await sut.GenerateAsync("system", "user", TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        capturedParams.Model.ToString().Should().Contain("claude-opus-4-20250514");
    }

    [Fact]
    public async Task GenerateAsync_UsesMaxTokensFromSettings()
    {
        // Arrange
        var customSettings = DefaultSettings with { MaxTokens = 8192 };
        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse("response");
            });

        var sut = new ClaudeCoachingLlm(_mockClient, customSettings, _logger);

        // Act
        await sut.GenerateAsync("system", "user", TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        capturedParams.MaxTokens.Should().Be(8192);
    }

    [Fact]
    public void ExtractTextContent_ReturnsEmpty_WhenResponseHasNoContent()
    {
        // Arrange
        var response = BuildEmptyResponse();

        // Act
        var actualText = ClaudeCoachingLlm.ExtractTextContent(response);

        // Assert
        actualText.Should().BeEmpty();
    }

    [Fact]
    public void ExtractTextContent_ReturnsSingleBlockText()
    {
        // Arrange
        var expectedText = "Single block content";
        var response = BuildTextResponse(expectedText);

        // Act
        var actualText = ClaudeCoachingLlm.ExtractTextContent(response);

        // Assert
        actualText.Should().Be(expectedText);
    }

    [Fact]
    public void ExtractTextContent_ConcatenatesMultipleTextBlocks()
    {
        // Arrange
        var response = BuildMultiTextResponse("First ", "Second");

        // Act
        var actualText = ClaudeCoachingLlm.ExtractTextContent(response);

        // Assert
        actualText.Should().Be("First Second");
    }

    [Fact]
    public async Task GenerateStructuredAsync_SendsOutputConfig_WithJsonSchema()
    {
        // Arrange
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 12,
                GoalDescription = "Run a marathon",
                Rationale = "Progressive build",
                Warnings = "None",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse(jsonResponse);
            });

        var sut = CreateSut();

        // Act
        var (result, usage) = await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system", "user message", TestContext.Current.CancellationToken);

        // Assert. OutputConfig carries a JsonOutputFormat with the MacroPlanOutput schema
        capturedParams.Should().NotBeNull();
        capturedParams.OutputConfig.Should().NotBeNull();
        var jsonFormat = capturedParams.OutputConfig.Format.Should().BeOfType<JsonOutputFormat>().Which;
        jsonFormat.Schema.Should().NotBeNull();
        jsonFormat.Schema.Should().ContainKey("properties");

        var propertiesJson = jsonFormat.Schema["properties"].GetRawText();
        var properties = JsonElement.Parse(propertiesJson);
        properties.TryGetProperty("total_weeks", out _).Should().BeTrue("schema should contain total_weeks");
        properties.TryGetProperty("goal_description", out _).Should().BeTrue("schema should contain goal_description");
        properties.TryGetProperty("phases", out _).Should().BeTrue("schema should contain phases");

        // Assert. Deserialized result is correct
        result.Should().NotBeNull();
        result.GoalDescription.Should().Be("Run a marathon");
        result.TotalWeeks.Should().Be(12);

        // Usage tuple element carries the per-call Anthropic counters so
        // PlanGenerationService can roll cache_hit_rate into the OTel emission.
        usage.Should().NotBeNull();
        usage.InputTokens.Should().Be(100);
        usage.OutputTokens.Should().Be(50);
    }

    [Fact]
    public async Task GenerateStructuredAsync_ReturnsAnthropicUsage_WithCacheTokenBreakdown_FromResponse()
    {
        // Arrange. Anthropic returns the prompt-cache breakdown counters
        // (cache_creation_input_tokens / cache_read_input_tokens) on every
        // response when a cache_control breakpoint is active. The adapter must
        // surface these via the second tuple element so PlanGenerationService
        // can compute chain-wide cache_hit_rate.
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 8,
                GoalDescription = "5K race",
                Rationale = "Short cycle",
                Warnings = "None",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(
                jsonResponse,
                cacheCreationInputTokens: 1234,
                cacheReadInputTokens: 5678));

        var sut = CreateSut();

        // Act
        var (_, usage) = await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system",
            "user message",
            schema: null,
            cacheControl: RunCoach.Api.Modules.Coaching.Models.CacheControl.Ephemeral1h,
            TestContext.Current.CancellationToken);

        // Assert
        usage.InputTokens.Should().Be(100);
        usage.OutputTokens.Should().Be(50);
        usage.CacheCreationInputTokens.Should().Be(1234);
        usage.CacheReadInputTokens.Should().Be(5678);
    }

    [Fact]
    public async Task GenerateStructuredAsync_CoercesMissingCacheTokens_ToZero()
    {
        // Arrange. When Anthropic omits the cache-* counters (e.g. no
        // cache_control breakpoint, or cache miss), the adapter must default
        // them to zero so chain-wide rollup arithmetic stays well-defined.
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 8,
                GoalDescription = "5K race",
                Rationale = "Short cycle",
                Warnings = "None",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(jsonResponse));

        var sut = CreateSut();

        // Act
        var (_, usage) = await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system",
            "user message",
            TestContext.Current.CancellationToken);

        // Assert
        usage.CacheCreationInputTokens.Should().Be(0);
        usage.CacheReadInputTokens.Should().Be(0);
    }

    [Fact]
    public async Task GenerateStructuredAsync_DeserializesTypedRecord_FromJsonResponse()
    {
        // Arrange
        var expected = new MacroPlanOutput
        {
            TotalWeeks = 16,
            GoalDescription = "Sub-2 hour half marathon",
            Rationale = "Focus on easy mileage",
            Warnings = "Build gradually",
            Phases =
            [
                new PlanPhaseOutput
                {
                    PhaseType = PhaseType.Base,
                    Weeks = 4,
                    WeeklyDistanceStartKm = 25,
                    WeeklyDistanceEndKm = 35,
                    IntensityDistribution = "80/20",
                    AllowedWorkoutTypes = [WorkoutType.Easy, WorkoutType.LongRun],
                    TargetPaceEasySecPerKm = 360,
                    TargetPaceFastSecPerKm = 300,
                    Notes = "Build aerobic foundation",
                    IncludesDeload = false,
                },
            ],
        };

        var jsonResponse = JsonSerializer.Serialize(
            expected,
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(jsonResponse));

        var sut = CreateSut();

        // Act
        var (actual, _) = await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actual.GoalDescription.Should().Be("Sub-2 hour half marathon");
        actual.TotalWeeks.Should().Be(16);
        actual.Phases.Should().HaveCount(1);
        actual.Phases[0].PhaseType.Should().Be(PhaseType.Base);
        actual.Phases[0].TargetPaceEasySecPerKm.Should().Be(360);
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsArgumentException_WhenSystemPromptIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                string.Empty, "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("systemPrompt");
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsArgumentException_WhenUserMessageIsEmpty()
    {
        // Arrange
        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", string.Empty, TestContext.Current.CancellationToken))
            .Should().ThrowAsync<ArgumentException>()
            .WithParameterName("userMessage");
    }

    [Fact]
    public async Task GenerateStructuredAsync_PropagatesCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns<Message>(callInfo =>
            {
                callInfo.ArgAt<CancellationToken>(1).ThrowIfCancellationRequested();
                return BuildTextResponse("should not reach");
            });

        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", "user", cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsPermanent_WhenResponseIsMalformedJson()
    {
        // Arrange. Feed malformed JSON to the adapter. It should report a permanent
        // failure and preserve the parsing error as its inner exception.
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("{ not valid json !!!"));

        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<PermanentCoachingLlmException>()
            .WithInnerException<PermanentCoachingLlmException, JsonException>();
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsPermanent_WhenRequiredFieldsAreMissing()
    {
        // Arrange. Return valid JSON that only has total_weeks but is missing
        // goal_description, phases, rationale, and warnings. System.Text.Json
        // enforces the C# 'required' keyword, so deserialization throws JsonException
        // for the missing required properties, which translates to a
        // PermanentCoachingLlmException.
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("""{"total_weeks": 12}"""));

        var sut = CreateSut();

        // Act & Assert
        await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<PermanentCoachingLlmException>()
            .WithInnerException<PermanentCoachingLlmException, JsonException>();
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsPermanent_WhenJsonIsNullLiteral()
    {
        // Arrange. Return the JSON literal "null", which deserializes to null
        // for reference types. While constrained decoding makes this structurally
        // unreachable in production, the guard prevents silent null propagation
        // if the invariant ever breaks, surfaced as a terminal failure.
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("null"));

        var sut = CreateSut();

        // Act & Assert
        var thrown = await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<PermanentCoachingLlmException>();
        thrown.Which.InnerException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Contain("null literal");
    }

    [Fact]
    public async Task GenerateStructuredAsync_ScrubsTrademarkedTerm_FromProseFields()
    {
        // Arrange. A response may include the trademarked term in
        // Macro.Rationale. The adapter is the single boundary every structured
        // output crosses, so the scrub must happen here, before deserialization.
        var leaked = new MacroPlanOutput
        {
            TotalWeeks = 16,
            GoalDescription = "10K race",
            Rationale = "Using Daniels' Running Formula, your VDOT sits around 38",
            Warnings = "Your vdot may fluctuate week to week",
            Phases = [],
        };
        var jsonResponse = JsonSerializer.Serialize(
            leaked,
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(jsonResponse));

        var sut = CreateSut();

        // Act
        var (actual, _) = await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system", "user message", TestContext.Current.CancellationToken);

        // Assert. Every prose field is clean and reads naturally.
        actual.Rationale.Should().Be(
            "Using Daniels' Running Formula, your pace-zone index sits around 38");
        actual.Warnings.Should().Be("Your pace-zone index may fluctuate week to week");
        actual.Rationale.Should().NotContainEquivalentOf("VDOT");
        actual.Warnings.Should().NotContainEquivalentOf("VDOT");
    }

    [Fact]
    public async Task GenerateAsync_ScrubsTrademarkedTerm_FromNarrativeText()
    {
        // Arrange. The plain-text surface must hold the same guarantee as the
        // structured one: ICoachingLlm never returns the trademarked term.
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("Your VDOT of 38 suggests an easy pace near 6:10/km."));

        var sut = CreateSut();

        // Act
        var actualText = await sut.GenerateAsync("system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actualText.Should().Be("Your pace-zone index of 38 suggests an easy pace near 6:10/km.");
    }

    [Fact]
    public void AsIChatClient_ReturnsNonNullIChatClient()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var chatClient = sut.AsIChatClient();

        // Assert
        chatClient.Should().NotBeNull();
        chatClient.Should().BeAssignableTo<IChatClient>();
    }

    [Fact]
    public async Task GenerateAsync_ThrowsPermanent_WhenStopReasonIsMaxTokens()
    {
        // Arrange. A max_tokens truncation is terminal. Retrying at the same
        // MaxTokens cannot yield a complete payload.
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("truncated content", "max_tokens"));

        var sut = CreateSut();

        // Act & Assert
        var thrown = await sut.Invoking(s => s.GenerateAsync("system", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<PermanentCoachingLlmException>();
        thrown.Which.InnerException!.Message.Should().Match("*truncated*max_tokens*");
    }

    [Fact]
    public async Task GenerateStructuredAsync_ThrowsPermanent_WhenStopReasonIsMaxTokens()
    {
        // Arrange
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 12,
                GoalDescription = "Run a marathon",
                Rationale = "Progressive build",
                Warnings = "None",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse(jsonResponse, "max_tokens"));

        var sut = CreateSut();

        // Act & Assert
        var thrown = await sut.Invoking(s => s.GenerateStructuredAsync<MacroPlanOutput>(
                "system", "user message", TestContext.Current.CancellationToken))
            .Should().ThrowAsync<PermanentCoachingLlmException>();
        thrown.Which.InnerException!.Message.Should().Match("*truncated*max_tokens*");
    }

    [Fact]
    public async Task GenerateAsync_DoesNotThrow_WhenStopReasonIsEndTurn()
    {
        // Arrange
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(BuildTextResponse("complete content", "end_turn"));

        var sut = CreateSut();

        // Act
        var actualText = await sut.GenerateAsync("system", "user message", TestContext.Current.CancellationToken);

        // Assert
        actualText.Should().Be("complete content");
    }

    [Fact]
    public void Dispose_DoesNotDisposeClient_WhenNotOwned()
    {
        // Arrange. Create a mock that implements both IAnthropicClient and IDisposable
        // so we can verify Dispose is NOT forwarded when _ownsClient is false.
        var disposableClient = Substitute.For<IAnthropicClient, IDisposable>();
        disposableClient.Messages.Returns(_mockMessages);
        var sut = new ClaudeCoachingLlm(disposableClient, DefaultSettings, _logger);

        // Act
        sut.Dispose();

        // Assert. The injected client's Dispose should NOT have been called
        ((IDisposable)disposableClient).DidNotReceive().Dispose();
    }

    [Fact]
    public void Dispose_DoesNotThrow_WhenClientIsNotDisposable()
    {
        // Arrange. The default mock only implements IAnthropicClient, not IDisposable.
        // The internal constructor sets _ownsClient = false, so this also exercises
        // the type-check guard (_client is IDisposable).
        var sut = CreateSut();

        // Act & Assert, should complete without throwing
        var act = () => sut.Dispose();
        act.Should().NotThrow();
    }

    [Fact]
    public async Task GenerateStructuredAsync_WithCacheControl1h_AttachesEphemeralBreakpointToSystemBlock()
    {
        // Arrange. Verify the SDK system parameter carries the cache_control marker.
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 12,
                GoalDescription = "Run a marathon",
                Rationale = "Progressive build",
                Warnings = "None",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse(jsonResponse);
            });

        var sut = CreateSut();

        // Act
        await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system prompt",
            "user message",
            schema: null,
            cacheControl: RunCoach.Api.Modules.Coaching.Models.CacheControl.Ephemeral1h,
            TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        capturedParams.System.Should().NotBeNull();
        var systemValue = capturedParams.System.Value;
        systemValue.Should().BeAssignableTo<IReadOnlyList<TextBlockParam>>();

        var blocks = (IReadOnlyList<TextBlockParam>)systemValue;
        blocks.Should().HaveCount(1);
        var firstBlock = blocks[0];
        firstBlock.Should().NotBeNull();
        firstBlock.CacheControl.Should().NotBeNull();
        firstBlock.CacheControl.Ttl!.ToString().Should().Contain("1h");
        firstBlock.Text.Should().Be("system prompt");
    }

    [Fact]
    public async Task GenerateStructuredAsync_WithCacheControl5m_AttachesEphemeralBreakpointWith5mTtl()
    {
        // Arrange
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 1,
                GoalDescription = "x",
                Rationale = "x",
                Warnings = "none",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse(jsonResponse);
            });

        var sut = CreateSut();

        // Act
        await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system prompt",
            "user",
            schema: null,
            cacheControl: RunCoach.Api.Modules.Coaching.Models.CacheControl.Ephemeral5m,
            TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        var blocks = (IReadOnlyList<TextBlockParam>)capturedParams.System!.Value!;
        var firstBlock = blocks[0];
        firstBlock.Should().NotBeNull();
        firstBlock.CacheControl.Should().NotBeNull();
        firstBlock.CacheControl.Ttl!.ToString().Should().Contain("5m");
    }

    [Fact]
    public async Task GenerateStructuredAsync_WithoutCacheControl_SendsSystemAsPlainString()
    {
        // Arrange. No cache_control: system should remain a string for back-compat.
        var jsonResponse = JsonSerializer.Serialize(
            new MacroPlanOutput
            {
                TotalWeeks = 1,
                GoalDescription = "x",
                Rationale = "x",
                Warnings = "none",
                Phases = [],
            },
            ClaudeCoachingLlm.StructuredOutputSerializerOptions);

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse(jsonResponse);
            });

        var sut = CreateSut();

        // Act
        await sut.GenerateStructuredAsync<MacroPlanOutput>(
            "system",
            "user",
            TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        capturedParams.System!.Value.Should().BeOfType<string>();
    }

    [Fact]
    public async Task GenerateStructuredAsync_WithProvidedSchema_UsesItVerbatim()
    {
        // Arrange. Caller supplies a pre-built schema dictionary; the LLM
        // adapter must NOT regenerate one from <typeparamref name="T"/>.
        var customSchema = new Dictionary<string, JsonElement>
        {
            ["type"] = ToJsonElement("object"),
            ["properties"] = ToJsonElement(new { custom = new { type = "string" } }),
            ["required"] = ToJsonElement(RequiredCustomFields),
            ["additionalProperties"] = ToJsonElement(false),
        };

        MessageCreateParams? capturedParams = null;
        _mockMessages
            .Create(Arg.Any<MessageCreateParams>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedParams = callInfo.ArgAt<MessageCreateParams>(0);
                return BuildTextResponse("{\"custom\":\"ok\"}");
            });

        var sut = CreateSut();

        // Act
        await sut.GenerateStructuredAsync<Dictionary<string, string>>(
            "system",
            "user",
            schema: customSchema,
            cacheControl: null,
            TestContext.Current.CancellationToken);

        // Assert
        capturedParams.Should().NotBeNull();
        var jsonFormat = capturedParams.OutputConfig!.Format.Should().BeOfType<JsonOutputFormat>().Which;
        jsonFormat.Schema.Should().ContainKey("properties");
        jsonFormat.Schema["properties"].GetRawText().Should().Contain("custom");
    }

    /// <summary>
    /// Builds a Message response with a single text content block. The
    /// optional <paramref name="cacheCreationInputTokens"/> and
    /// <paramref name="cacheReadInputTokens"/> parameters surface the two
    /// prompt-cache breakdown counters Anthropic emits when a
    /// <c>cache_control</c> breakpoint is in play, they default to <c>null</c>
    /// (i.e. omitted from the wire envelope) so existing tests that don't care
    /// about cache stats remain byte-identical.
    /// </summary>
    private static Message BuildTextResponse(
        string text,
        string stopReason = "end_turn",
        long? cacheCreationInputTokens = null,
        long? cacheReadInputTokens = null)
    {
        var usageObject = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["input_tokens"] = 100,
            ["output_tokens"] = 50,
        };
        if (cacheCreationInputTokens is not null)
        {
            usageObject["cache_creation_input_tokens"] = cacheCreationInputTokens.Value;
        }

        if (cacheReadInputTokens is not null)
        {
            usageObject["cache_read_input_tokens"] = cacheReadInputTokens.Value;
        }

        var raw = new Dictionary<string, JsonElement>
        {
            ["id"] = ToJsonElement("msg_test_001"),
            ["type"] = ToJsonElement("message"),
            ["role"] = ToJsonElement("assistant"),
            ["model"] = ToJsonElement("claude-sonnet-4-5-20250514"),
            ["stop_reason"] = ToJsonElement(stopReason),
            ["content"] = ToJsonElement(new[]
            {
                new { type = "text", text },
            }),
            ["usage"] = ToJsonElement(usageObject),
        };

        return Message.FromRawUnchecked(raw);
    }

    private static Message BuildMultiTextResponse(params string[] texts)
    {
        var contentArray = texts.Select(t => new { type = "text", text = t }).ToArray();

        var raw = new Dictionary<string, JsonElement>
        {
            ["id"] = ToJsonElement("msg_test_002"),
            ["type"] = ToJsonElement("message"),
            ["role"] = ToJsonElement("assistant"),
            ["model"] = ToJsonElement("claude-sonnet-4-5-20250514"),
            ["stop_reason"] = ToJsonElement("end_turn"),
            ["content"] = ToJsonElement(contentArray),
            ["usage"] = ToJsonElement(new { input_tokens = 100, output_tokens = 50 }),
        };

        return Message.FromRawUnchecked(raw);
    }

    private static Message BuildEmptyResponse()
    {
        var raw = new Dictionary<string, JsonElement>
        {
            ["id"] = ToJsonElement("msg_test_003"),
            ["type"] = ToJsonElement("message"),
            ["role"] = ToJsonElement("assistant"),
            ["model"] = ToJsonElement("claude-sonnet-4-5-20250514"),
            ["stop_reason"] = ToJsonElement("end_turn"),
            ["content"] = ToJsonElement(Array.Empty<object>()),
            ["usage"] = ToJsonElement(new { input_tokens = 100, output_tokens = 0 }),
        };

        return Message.FromRawUnchecked(raw);
    }

    private static JsonElement ToJsonElement(object value)
    {
        var json = JsonSerializer.Serialize(value);
        return JsonElement.Parse(json);
    }

    private ClaudeCoachingLlm CreateSut()
    {
        return new ClaudeCoachingLlm(_mockClient, DefaultSettings, _logger);
    }
}
