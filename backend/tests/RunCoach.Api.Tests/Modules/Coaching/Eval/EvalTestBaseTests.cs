using FluentAssertions;
using Microsoft.Extensions.AI;
using NSubstitute;
using RunCoach.Api.Tests.Modules.Training.Profiles;

namespace RunCoach.Api.Tests.Modules.Coaching.Eval;

/// <summary>
/// Unit tests for <see cref="EvalTestBase"/> static helpers and infrastructure.
/// These tests do NOT require an API key since they only test non-LLM functionality.
/// </summary>
public sealed class EvalTestBaseTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Replay")]
    [InlineData("replay")]
    public void ResolveCacheMode_NotRecord_ReplaysEvenWithApiKey(string? value)
    {
        EvalTestBase.ResolveCacheMode(value, hasApiKey: true).Should().Be(EvalCacheMode.Replay);
    }

    [Theory]
    [InlineData("Record")]
    [InlineData("record")]
    [InlineData(" RECORD ")]
    public void ResolveCacheMode_ExplicitRecordWithApiKey_ReturnsRecord(string value)
    {
        EvalTestBase.ResolveCacheMode(value, hasApiKey: true).Should().Be(EvalCacheMode.Record);
    }

    [Fact]
    public void ResolveCacheMode_RecordWithoutApiKey_Throws()
    {
        var act = () => EvalTestBase.ResolveCacheMode("Record", hasApiKey: false);

        act.Should().Throw<InvalidOperationException>().WithMessage("*requires a valid Anthropic API key*");
    }

    [Theory]
    [InlineData("Auto")]
    [InlineData("Recrod")]
    [InlineData("1")]
    public void ResolveCacheMode_UnknownValue_Throws(string value)
    {
        var act = () => EvalTestBase.ResolveCacheMode(value, hasApiKey: true);

        act.Should().Throw<InvalidOperationException>().WithMessage($"*Unknown EVAL_CACHE_MODE '{value}'*");
    }

    [Fact]
    public async Task ReplayGuardChatClient_ThrowsWithClientName()
    {
        var innerStub = Substitute.For<IChatClient>();
        using var client = new ReplayGuardChatClient(innerStub, "sonnet");

        var act = () => client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "test")],
            cancellationToken: TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Cache miss for 'sonnet' client*")
            .WithMessage("*EVAL_CACHE_MODE=Record*");
    }

    [Fact]
    public void LoadProfile_ValidName_ReturnsProfile()
    {
        // Arrange & Act
        var profile = EvalTestBase.LoadProfile("sam");

        // Assert
        profile.Should().NotBeNull();
        profile.UserProfile.Name.Should().Be("Sam");
    }

    [Fact]
    public void LoadProfile_CaseInsensitive_ReturnsProfile()
    {
        // Arrange & Act
        var profile = EvalTestBase.LoadProfile("Sarah");

        // Assert
        profile.Should().NotBeNull();
        profile.UserProfile.Name.Should().Be("Sarah");
    }

    [Fact]
    public void LoadProfile_InvalidName_ThrowsArgumentException()
    {
        // Arrange & Act
        var act = () => EvalTestBase.LoadProfile("unknown");

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithParameterName("name")
            .WithMessage("*Unknown profile*");
    }

    [Fact]
    public void LoadProfile_AllFiveProfiles_LoadSuccessfully()
    {
        // Arrange
        var expectedNames = new[] { "sarah", "sam", "maria", "james", "priya" };

        // Act & Assert
        foreach (var name in expectedNames)
        {
            var profile = EvalTestBase.LoadProfile(name);
            profile.Should().NotBeNull(because: $"profile '{name}' should be loadable");
            profile.UserProfile.Should().NotBeNull();
            profile.GoalState.Should().NotBeNull();
        }
    }

    [Fact]
    public void GetOutputDirectory_ReturnsPathContainingEvalResults()
    {
        // Arrange & Act
        var actualDir = EvalTestBase.GetOutputDirectory();

        // Assert
        actualDir.Should().EndWith("eval-results");
        actualDir.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task WriteEvalResultAsync_WritesJsonFile()
    {
        // Arrange
        var scenarioName = $"test-write-{Guid.NewGuid():N}";
        var testData = new { Message = "test eval output", Timestamp = DateTime.UtcNow.ToString("o") };

        try
        {
            // Act
            await EvalTestBase.WriteEvalResultAsync(scenarioName, testData, TestContext.Current.CancellationToken);

            // Assert
            var outputPath = Path.Combine(EvalTestBase.GetOutputDirectory(), $"{scenarioName}.json");
            File.Exists(outputPath).Should().BeTrue();

            var content = await File.ReadAllTextAsync(outputPath, TestContext.Current.CancellationToken);
            content.Should().Contain("test eval output");
        }
        finally
        {
            // Cleanup
            var outputPath = Path.Combine(EvalTestBase.GetOutputDirectory(), $"{scenarioName}.json");
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }
}
