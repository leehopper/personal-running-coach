using FluentAssertions;
using NSubstitute;
using RunCoach.Api.Modules.Coaching.Conversation;
using Wolverine.ErrorHandling;

namespace RunCoach.Api.Tests.Modules.Coaching.Conversation;

/// <summary>Unit tests for the retry rule on a runner's shared conversation stream.</summary>
public sealed class ConversationStreamConflictsTests
{
    [Fact]
    public void Retry_AddsOneRule()
    {
        // Arrange
        var policies = Substitute.For<IWithFailurePolicies>();
        var actualRules = new FailureRuleCollection();
        policies.Failures.Returns(actualRules);

        // Act
        ConversationStreamConflicts.Retry(policies);

        // Assert
        actualRules.Should().ContainSingle();
    }

    [Theory]
    [InlineData(typeof(PostUserConversationTurnHandler))]
    [InlineData(typeof(PostCoachConversationTurnHandler))]
    [InlineData(typeof(PostScriptedSafetyTurnHandler))]
    public void EveryConversationWriter_ExposesTheConfigureHook(Type handler)
    {
        // Wolverine finds this method by name and signature, so a rename would drop the rule silently.
        handler.GetMethod("Configure", [typeof(Wolverine.Runtime.Handlers.HandlerChain)]).Should().NotBeNull();
    }
}
