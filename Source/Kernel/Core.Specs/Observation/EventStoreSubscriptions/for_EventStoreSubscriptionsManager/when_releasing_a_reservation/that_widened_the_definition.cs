// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_releasing_a_reservation;

public class that_widened_the_definition : given.a_manager_reading_durable_records
{
    readonly EventType _otherEventType = new("other-event-type", EventTypeGeneration.First);
    Guid _token;

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType));
        _token = Guid.NewGuid();
        await _manager.Reserve(Definition(EventType, _otherEventType), _token);
    }

    async Task Because() => await _manager.ReleaseReservation(SubscriptionName, _token);

    [Fact] async Task should_restore_the_exact_previous_event_types() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType);
}
