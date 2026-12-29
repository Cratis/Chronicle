// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class and_the_source_event_store_does_not_exist : given.a_manager_over_several_namespaces
{
    async Task Establish()
    {
        _eventStores.Remove("Source");
        await SeedPublishedRegistration();
        _history.Commit(SubscriptionName, new EventStoreSubscriptionRemoved());
    }

    Task Because() => _manager.Remove(SubscriptionName);

    [Fact] void should_not_ask_for_the_namespaces_of_the_source() => _sourceNamespacesRequested.ShouldBeEmpty();
    [Fact] void should_not_ask_for_an_observer_on_the_source() => RequestedKeys.ShouldBeEmpty();
    [Fact] void should_not_ask_for_the_storage_of_the_source() => _storage.DidNotReceive().GetEventStore("Source");
    [Fact] async Task should_remove_the_subscription() => (await _history.Store.Get(SubscriptionName)).ShouldBeNull();
    [Fact] void should_not_leave_the_removal_to_a_retry() => _logger.Warnings.ShouldBeEmpty();
}
