// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

public class and_the_source_event_store_does_not_exist : given.a_manager_over_several_namespaces
{
    Exception? _error;

    async Task Establish()
    {
        _eventStores.Remove("Source");
        await SeedPublishedRegistration();
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.WaitUntilSubscribed(SubscriptionName, TimeSpan.Zero));

    [Fact] void should_not_wait_for_the_source() => _error.ShouldBeNull();
    [Fact] void should_not_ask_for_the_namespaces_of_the_source() => _sourceNamespacesRequested.ShouldBeEmpty();
    [Fact] void should_not_ask_for_an_observer_on_the_source() => RequestedKeys.ShouldBeEmpty();
    [Fact] void should_not_ask_for_the_storage_of_the_source() => _storage.DidNotReceive().GetEventStore("Source");
}
