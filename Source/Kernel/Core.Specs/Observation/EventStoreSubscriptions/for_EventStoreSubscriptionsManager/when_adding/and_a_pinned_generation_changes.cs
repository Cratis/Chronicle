// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_a_pinned_generation_changes : given.a_manager_reading_durable_records
{
    readonly EventType _otherEventType = new("other-event-type", EventTypeGeneration.First);
    readonly EventType _newerEventType = new(EventType.Id, new EventTypeGeneration(2));

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType, _otherEventType) with { GenerationDelivery = EventGenerationDelivery.Pinned });
    }

    async Task Because() => await _manager.Add(Definition(_newerEventType) with { GenerationDelivery = EventGenerationDelivery.Pinned });

    [Fact] async Task should_replace_the_pin_of_that_event_type_and_keep_the_other_pins() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(_newerEventType, _otherEventType);
}
