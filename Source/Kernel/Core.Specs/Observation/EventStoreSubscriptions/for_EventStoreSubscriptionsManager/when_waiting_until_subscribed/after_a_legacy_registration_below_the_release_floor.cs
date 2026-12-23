// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

[PerFactSpecificationLifecycle]
public class after_a_legacy_registration_below_the_release_floor : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        foreach (var name in Namespaces)
        {
            TrackInstalledEventTypes(name);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_establish_the_committed_definition_without_reactor_delivery(bool hasOlderRow)
    {
        if (hasOlderRow)
        {
            await SeedPublishedRegistration(Definition());
            await _manager.Add(Definition());
        }

        var updated = Definition(EventType, SecondEventType);
        await _manager.Reserve(updated, Guid.NewGuid());
        _history.Commit(updated);
        await _manager.SourceEventStoreAdded(updated.SourceEventStore);
        await _manager.WaitUntilSubscribed(updated.Identifier, TimeSpan.Zero);

        (await _history.Store.Get(updated.Identifier))!.EventTypes.ShouldContainOnly(EventType, SecondEventType);
        foreach (var name in Namespaces)
        {
            (await ObserverOf(name).GetSubscription()).EventTypes.ShouldContainOnly(EventType, SecondEventType);
        }
    }

    [Fact]
    async Task should_not_report_an_old_row_ready_when_history_cannot_be_read()
    {
        await SeedPublishedRegistration(Definition());
        await _manager.Add(Definition());
        var updated = Definition(EventType, SecondEventType);
        await _manager.Reserve(updated, Guid.NewGuid());
        _history.Commit(updated);
        await _manager.ReleaseReservation(updated.Identifier, Guid.Empty);
        _history.FailRead = true;

        var error = await Catch.Exception(() => _manager.WaitUntilSubscribed(updated.Identifier, TimeSpan.Zero));

        error.ShouldBeOfExactType<TimeoutException>();
    }

    [Fact]
    async Task should_establish_the_committed_definition_after_the_manager_restarted()
    {
        var updated = Definition(EventType, SecondEventType);
        await CreateManager(async () =>
        {
            await SeedPublishedRegistration(Definition());
            _history.Commit(updated);
        });
        foreach (var name in Namespaces)
        {
            TrackInstalledEventTypes(name);
        }

        await _manager.WaitUntilSubscribed(updated.Identifier, TimeSpan.Zero);

        (await _history.Store.Get(updated.Identifier))!.EventTypes.ShouldContainOnly(EventType, SecondEventType);
    }

    [Fact]
    async Task should_time_out_for_a_reservation_that_was_never_committed()
    {
        await _manager.Reserve(Definition(), Guid.NewGuid());

        var error = await Catch.Exception(() => _manager.WaitUntilSubscribed(SubscriptionName, TimeSpan.Zero));

        error.ShouldBeOfExactType<TimeoutException>();
        (await _history.Store.Get(SubscriptionName)).ShouldBeNull();
    }

    [Fact]
    async Task should_keep_a_published_row_that_is_not_committed_but_not_report_it_ready()
    {
        await _manager.Add(Definition());
        await _manager.Reserve(Definition(), Guid.NewGuid());

        var error = await Catch.Exception(() => _manager.WaitUntilSubscribed(SubscriptionName, TimeSpan.Zero));

        error.ShouldBeOfExactType<TimeoutException>();
        (await _history.Store.Get(SubscriptionName)).ShouldNotBeNull();
    }

    [Fact]
    async Task should_report_a_published_row_ready_when_its_commit_arrives_during_the_wait()
    {
        await _manager.Add(Definition());
        var wait = _manager.WaitUntilSubscribed(SubscriptionName, TimeSpan.FromSeconds(5));
        var readyBeforeTheCommit = wait.IsCompleted;
        _history.Commit(Definition());

        await wait;

        readyBeforeTheCommit.ShouldBeFalse();
    }

    void TrackInstalledEventTypes(string name)
    {
        var observer = _silo.GrainFactory.GetGrain<IObserver>(KeyFor(name));
        var installed = ObserverSubscription.Unsubscribed;
        observer.GetSubscription().Returns(_ => installed);
        observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), "Target", automatic: true).Returns(call =>
        {
            installed = SubscriptionsManagerContext.LiveSubscription("Target", call.Arg<EventTypeSet>());
            return Task.CompletedTask;
        });
    }
}
