// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_the_existing_definition_lists_a_type_twice : given.a_manager_reading_durable_records
{
    readonly EventType _newEventType = new("new-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType, EventType));
    }

    async Task Because() => await _manager.Add(Definition(_newEventType, _newEventType));

    [Fact] async Task should_list_every_type_once_with_the_incoming_first() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ToArray().ShouldEqual([_newEventType, EventType]);
}
