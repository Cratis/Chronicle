// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class after_a_registration_below_the_release_floor : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);

        // Durable records that look healthy must not make the tick skip the refresh the registration left behind.
        _recorded.UnionWith(Namespaces);
        await CreateManager();
        await _manager.Add(Definition());
    }

    Task Because() => Tick();

    [Fact]
    async Task should_subscribe_the_observer_to_the_delivered_event_types() =>
        await ObserverOf("Tenant1").Received(1).Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            ObserverType.External, Arg.Is<EventTypeSet>(types => types.SequenceEqual(new[] { EventType })), Arg.Any<SiloAddress>(), "Target", automatic: true);
}
