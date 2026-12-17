// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.when_folding;

public class with_an_erased_registration : given.a_subscription_history
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void should_block_without_reinstating_a_preceding_unrestricted_registration(bool precedeWithUnrestricted, bool unreadable)
    {
        var restricted = Added(16, new("source", [new("restricted", 1)]) { NamedTags = [new("audience", "internal")] });
        if (unreadable)
        {
            _serializer.Deserialize(restricted).Returns(_ => throw new JsonException());
        }
        else
        {
            restricted = Redact(restricted);
        }

        var history = precedeWithUnrestricted ? new[] { Added(12, new("source", [new("unrestricted", 1)])), restricted } : [restricted];
        var blocked = Assert.IsType<EventStoreSubscriptionLifecycle.Blocked>(EventStoreSubscriptionLifecycle.Fold(history, _serializer));

        blocked.HistoricSources.ShouldContainOnly(precedeWithUnrestricted ? new[] { (EventStoreName)"source" } : []);
    }

    [Fact]
    void should_start_a_fresh_union_and_exclude_erased_registrations_from_historic_sources()
    {
        var first = Added(12, new("source", [new("first", 1)]));
        var erased = Redact(Added(16, new("erased-source", [new("erased", 1)])));
        var latest = Added(18, new("source", [new("latest", 1)]));

        var live = Assert.IsType<EventStoreSubscriptionLifecycle.Live>(EventStoreSubscriptionLifecycle.Fold([first, erased, latest], _serializer));

        live.Definition.EventTypes.ShouldContainOnly(new EventType("latest", 1));
        live.LifetimeStart.ShouldEqual((EventSequenceNumber)18);
        live.HistoricSources.ShouldContainOnly((EventStoreName)"source");
    }
}
