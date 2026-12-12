// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using ContractEventStoreSubscriptionDefinition = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

/// <summary>
/// With [A,B] active, an Unsubscribe and a Subscribe([A]) may not have reached the manager yet. The following Subscribe([A,B])
/// reads the stale [A,B] and must still append, or only [A] remains once the earlier events are folded.
/// </summary>
public class an_identical_subscription_to_a_stale_widened_definition : given.a_service_that_can_add
{
    const string SubscriptionId = "test-subscription-id";
    const string SourceEventStore = "source-event-store";
    const string First = "first-event-type";
    const string Second = "second-event-type";

    void Establish() => _existing =
    [
        new(SubscriptionId, SourceEventStore, [new(First, EventTypeGeneration.First), new(Second, EventTypeGeneration.First)])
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
                EventTypes =
                [
                    new() { Id = First, Generation = EventTypeGeneration.FirstValue },
                    new() { Id = Second, Generation = EventTypeGeneration.FirstValue }
                ]
            }
        ]
    });

    [Fact] async Task should_append_a_subscription_added_event() =>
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
