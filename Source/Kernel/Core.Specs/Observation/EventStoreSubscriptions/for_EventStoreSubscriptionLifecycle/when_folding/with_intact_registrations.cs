// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_intact_registrations : given.a_subscription_history
{
    [Theory]
    [InlineData(EventGenerationDelivery.Compatibility)]
    [InlineData(EventGenerationDelivery.Pinned)]
    public void should_union_types_using_the_latest_generation_for_a_repeated_type(EventGenerationDelivery mode)
    {
        var first = Added(12, new("source", [new("first", 1), new("shared", 1)]) { GenerationDelivery = mode });
        var second = Added(16, new("source", [new("shared", 2), new("second", 1)]) { GenerationDelivery = mode });

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold([first, second], _serializer));

        live.Definition.EventTypes.ShouldContainOnly(new EventType("first", 1), new EventType("shared", 2), new EventType("second", 1));
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)12);
        live.HistoricSources.ShouldContainOnly((EventStoreName)"source");
    }

    [Theory]
    [InlineData("other-source", EventGenerationDelivery.Compatibility)]
    [InlineData("source", EventGenerationDelivery.Pinned)]
    public void should_replace_the_definition_when_the_source_or_mode_changes(string source, EventGenerationDelivery mode)
    {
        var first = Added(12, new("source", [new("first", 1)]));
        var second = Added(16, new(source, [new("second", 1)]) { GenerationDelivery = mode });

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold([first, second], _serializer));

        (live.Definition.SourceEventStore, live.Definition.GenerationDelivery).ShouldEqual(((EventStoreName)source, mode));
        live.Definition.EventTypes.ShouldContainOnly(new EventType("second", 1));
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)12);
    }
}
