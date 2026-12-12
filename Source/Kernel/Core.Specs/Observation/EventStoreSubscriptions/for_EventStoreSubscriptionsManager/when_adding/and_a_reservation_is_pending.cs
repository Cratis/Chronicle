// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_a_reservation_is_pending : given.a_manager_reading_durable_records
{
    readonly EventType _reservedEventType = new("reserved-event-type", EventTypeGeneration.First);
    readonly EventType _committedEventType = new("committed-event-type", EventTypeGeneration.First);
    Guid _token;
    bool _released;

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType));
        _token = Guid.NewGuid();
        await _manager.Reserve(Definition(_reservedEventType), _token);
    }

    async Task Because()
    {
        await _manager.Add(Definition(_committedEventType));
        _released = await _manager.ReleaseReservation(SubscriptionName, _token);
    }

    [Fact] void should_not_release_a_superseded_reservation() => _released.ShouldBeFalse();

    [Fact] async Task should_keep_the_committed_types_without_the_reserved_only_type() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType, _committedEventType);
}
