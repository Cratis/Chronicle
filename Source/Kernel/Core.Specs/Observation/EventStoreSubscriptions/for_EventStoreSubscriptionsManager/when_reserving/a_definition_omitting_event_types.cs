// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_reserving;

public class a_definition_omitting_event_types : given.a_manager_reading_durable_records
{
    readonly EventType _otherEventType = new("other-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType, _otherEventType));
    }

    async Task Because() => await _manager.Reserve(Definition(EventType), Guid.NewGuid());

    [Fact] async Task should_retain_the_omitted_type_during_the_reservation() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType, _otherEventType);
}
