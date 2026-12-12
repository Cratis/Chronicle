// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_the_generation_delivery_changes : given.a_manager_reading_durable_records
{
    readonly EventType _otherEventType = new("other-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType, _otherEventType));
    }

    async Task Because() => await _manager.Add(Definition(EventType) with { GenerationDelivery = EventGenerationDelivery.Pinned });

    [Fact] async Task should_replace_the_event_types_with_the_new_definition() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType);
}
