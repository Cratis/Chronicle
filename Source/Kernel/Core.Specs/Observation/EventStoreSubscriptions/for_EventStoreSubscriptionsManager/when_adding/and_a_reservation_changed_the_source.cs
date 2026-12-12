// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_a_reservation_changed_the_source : given.a_manager_reading_durable_records
{
    readonly EventType _committedEventType = new("committed-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType));
        await _manager.Reserve(Definition(EventType) with { SourceEventStore = "Other" }, Guid.NewGuid());
    }

    async Task Because() => await _manager.Add(Definition(_committedEventType));

    [Fact] async Task should_widen_the_committed_definition_rather_than_the_reserved_one() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType, _committedEventType);
}
