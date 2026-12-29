// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class while_the_event_stores_cannot_be_read : given.a_manager_over_several_namespaces
{
    bool _canBeRead;
    bool _unsubscribedBeforeTheyCouldBeRead;

    async Task Establish()
    {
        _observersAreSubscribed = true;
        await SeedPublishedRegistration();
        _history.Commit(SubscriptionName, new EventStoreSubscriptionRemoved());
        _storage.GetEventStores().Returns<IEnumerable<EventStoreName>>(_ => _canBeRead ? _eventStores : throw new InvalidOperationException("The event stores could not be read."));
    }

    async Task Because()
    {
        await _manager.Remove(SubscriptionName);
        _unsubscribedBeforeTheyCouldBeRead = WasUnsubscribed("Tenant1");
        _canBeRead = true;
        await _manager.ReceiveReminder($"event-store-subscription-subscribe:{SubscriptionName}", default);
    }

    [Fact] void should_not_take_the_source_for_missing() => _logger.Failures.Count.ShouldEqual(1);
    [Fact] void should_not_unsubscribe_before_they_can_be_read() => _unsubscribedBeforeTheyCouldBeRead.ShouldBeFalse();
    [Fact] void should_unsubscribe_once_they_can_be_read() => WasUnsubscribed("Tenant1").ShouldBeTrue();

    bool WasUnsubscribed(string @namespace) =>
        _observers.TryGetValue(KeyFor(@namespace), out var observer)
        && observer.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserver.UnsubscribeIfInstallation));
}
