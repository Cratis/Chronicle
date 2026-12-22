// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
    void should_not_wait_for_any_observer() => ObserverCalls.ShouldEqual(0);

    [Fact]
    async Task should_schedule_the_subscription_reminder() =>
        (await _manager.GetReminder(ReminderName)).ShouldNotBeNull();
}
