// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class below_the_release_floor : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        _history.Commit(Definition(EventType, SecondEventType));
    }

    async Task Because() => await _manager.Add(Definition());

    [Fact]
    async Task should_publish_the_delivered_event_types() =>
        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType);

    [Fact]
    async Task should_subscribe_the_observer_to_the_delivered_event_types() =>
        await ObserverOf("Tenant1").Received(1).Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            ObserverType.External, Arg.Is<EventTypeSet>(types => types.SequenceEqual(new[] { EventType })), Arg.Any<SiloAddress>(), "Target", automatic: true);
}
