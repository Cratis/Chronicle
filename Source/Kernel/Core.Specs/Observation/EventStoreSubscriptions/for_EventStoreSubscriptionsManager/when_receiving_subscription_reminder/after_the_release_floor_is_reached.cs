// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class after_the_release_floor_is_reached : given.a_manager_reading_durable_records
{
    IReadOnlyList<EventType> _eventTypesAfterTick;

    Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        return CreateManager(() =>
        {
            _history.Commit(Definition(EventType, SecondEventType));
            return _history.Store.Save(Definition());
        });
    }

    async Task Because()
    {
        _releases!.Summarize().Returns(AtFloor);
        await Tick();
        _eventTypesAfterTick = (await _history.Store.Get(SubscriptionName))!.EventTypes.ToArray();
        await _manager.Add(Definition());
    }

    [Fact]
    void should_catch_up_from_committed_history_without_reactivation() =>
        _eventTypesAfterTick.ShouldContainOnly(EventType, SecondEventType);

    [Fact]
    void should_discover_committed_subscriptions_only_once_on_the_transition() =>
        _history.HistoryReadScopes.Count(scope => scope is null).ShouldEqual(1);
}
