// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_source_event_store_is_added;

public class and_its_name_has_another_casing : given.a_manager_over_several_namespaces
{
    async Task Establish()
    {
        _eventStores.Remove("Source");
        await _manager.Add(DefinitionFor());
        foreach (var observer in _observers.Values)
        {
            observer.ClearReceivedCalls();
        }

        _eventStores.Add("SOURCE");
    }

    Task Because() => _manager.SourceEventStoreAdded("SOURCE");

    [Fact] void should_attach_to_the_namespaces_the_source_has() => WasSubscribed("Tenant1").ShouldBeTrue();
}
