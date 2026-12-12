// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_a_registration_adds_an_event_type : given.a_manager_reading_durable_records
{
    readonly EventType _newEventType = new("new-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType));
    }

    async Task Because() => await _manager.Add(Definition(_newEventType));

    [Fact] async Task should_keep_the_previous_type_alongside_the_new_type() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType, _newEventType);
}
