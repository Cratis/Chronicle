// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class after_a_downgrade : given.a_manager_reading_durable_records
{
    int _readsBeforeDowngrade;

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(AtFloor);
        await CreateManager(() =>
        {
            _history.Commit(Definition(EventType, SecondEventType));
            return Task.CompletedTask;
        });
        _readsBeforeDowngrade = _history.SystemSequenceReads;
        _releases.Summarize().Returns(MixedReleases);
    }

    Task Because() => _manager.Add(Definition());

    [Fact]
    async Task should_publish_the_delivered_event_types() =>
        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType);

    [Fact]
    void should_not_consult_committed_history() => _history.SystemSequenceReads.ShouldEqual(_readsBeforeDowngrade);
}
