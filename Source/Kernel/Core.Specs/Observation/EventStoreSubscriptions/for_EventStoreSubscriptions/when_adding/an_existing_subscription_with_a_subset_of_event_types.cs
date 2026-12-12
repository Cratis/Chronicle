// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using ContractEventStoreSubscriptionDefinition = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_existing_subscription_with_a_subset_of_event_types : given.a_service_that_can_add
{
    const string SubscriptionId = "test-subscription-id";
    const string SourceEventStore = "source-event-store";
    const string ExistingEventType = "existing-event-type";

    void Establish() => _existing =
    [
        new(
            SubscriptionId,
            SourceEventStore,
            [new(ExistingEventType, EventTypeGeneration.First), new("other-event-type", EventTypeGeneration.First)])
    ];

    async Task Because() => await _service.Add(new AddEventStoreSubscriptions
    {
        TargetEventStore = "target-event-store",
        Subscriptions =
        [
            new ContractEventStoreSubscriptionDefinition
            {
                Identifier = SubscriptionId,
                SourceEventStore = SourceEventStore,
                EventTypes = [new() { Id = ExistingEventType, Generation = EventTypeGeneration.FirstValue }]
            }
        ]
    });

    [Fact] async Task should_append_a_subscription_added_event_because_a_removal_may_be_in_flight() =>
        await _eventSequence.Received(1).Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<EventStoreSubscriptionAdded>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>());

    [Fact] async Task should_wait_until_the_subscription_is_ready() =>
        await _subscriptionsManager.Received(1).WaitUntilSubscribed(SubscriptionId, Arg.Any<TimeSpan>());
}
