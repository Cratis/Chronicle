// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class and_the_source_event_store_does_not_exist : given.a_manager_over_several_namespaces
{
    async Task Establish()
    {
        _eventStores.Remove("Source");
        await _manager.Add(DefinitionFor());
    }

    async Task Because()
    {
        await _manager.ReceiveReminder($"event-store-subscription-subscribe:{SubscriptionName}", default);
        await _manager.ReceiveReminder($"event-store-subscription-subscribe:{SubscriptionName}", default);
    }

    [Fact] void should_not_ask_for_the_namespaces_of_the_source() => _sourceNamespacesRequested.ShouldBeEmpty();
    [Fact] void should_not_ask_for_an_observer_on_the_source() => RequestedKeys.ShouldBeEmpty();
    [Fact] void should_not_ask_for_the_storage_of_the_source() => _storage.DidNotReceive().GetEventStore("Source");
    [Fact] void should_warn_once_naming_the_subscription_and_the_source() => _logger.Warnings.Count(message => message.Contains($"'{SubscriptionName}'", StringComparison.Ordinal) && message.Contains("'Source'", StringComparison.Ordinal)).ShouldEqual(1);
}
