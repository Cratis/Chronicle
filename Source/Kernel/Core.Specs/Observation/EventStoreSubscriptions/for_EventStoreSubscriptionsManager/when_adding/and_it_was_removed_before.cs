// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class and_it_was_removed_before : given.a_manager_reading_durable_records
{
    readonly EventType _otherEventType = new("other-event-type", EventTypeGeneration.First);

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(Definition(EventType, _otherEventType));
        await _manager.Remove(SubscriptionName);
    }

    async Task Because() => await _manager.Add(Definition(EventType));

    [Fact] async Task should_only_have_the_types_of_the_new_registration() =>
        (await _manager.GetSubscriptionDefinitions()).Single().EventTypes.ShouldContainOnly(EventType);
}
