using FluentAssertions;
using JasperFx.Events;
using Marten;
using RunCoach.Api.Infrastructure;
using RunCoach.Api.Modules.Training.Plan;
using RunCoach.Api.Tests.Infrastructure;

namespace RunCoach.Api.Tests.Modules.Training.Plan;

/// <summary>
/// Name both event types explicitly. A test that only loops over the registry
/// would miss a deleted registration.
/// </summary>
public sealed class PlanAdaptationEventRegistrationTests(RunCoachAppFactory factory)
{
    public static TheoryData<Type> AdaptationEventTypes() =>
    [
        typeof(PlanAdaptedFromLog),
        typeof(SafetySignalRaised),
    ];

    [Theory]
    [MemberData(nameof(AdaptationEventTypes))]
    public void AdaptationEvent_IsRegistered_WithSchemaVersionSuffix(Type adaptationEventType)
    {
        // Check both event registrations explicitly so removing either one fails this test.
        MartenConfiguration.RegisteredEventTypes.Should().Contain(
            adaptationEventType,
            because: $"{adaptationEventType.Name} must be listed in RegisteredEventTypes so it is schema-version-tagged");

        // Arrange. Bare production-shape store; no session opened.
        using var store = DocumentStore.For(opts =>
        {
            MartenConfiguration.Apply(opts, factory.ConnectionString);
        });

        // Act. The EventGraph as registered by MartenConfiguration.Apply.
        IReadOnlyList<IEventType> known = store.Events.AllKnownEventTypes();

        // Assert. The event is present (caught the omission) and carries the
        // _v{N} schema-version suffix, independently of RegisteredEventTypes.
        var mapping = known.SingleOrDefault(m => m.EventType == adaptationEventType);
        mapping.Should().NotBeNull(
            because: $"{adaptationEventType.Name} must be listed in MartenConfiguration.RegisteredEventTypes; " +
                     "a missing entry persists the event without a schema-version suffix and is silently dropped by SkipUnknownEvents");
        mapping.EventTypeName.Should().MatchRegex(
            @"_v\d+$",
            because: $"{adaptationEventType.Name} must carry the MapEventTypeWithSchemaVersion<T>(N) suffix");
    }
}
