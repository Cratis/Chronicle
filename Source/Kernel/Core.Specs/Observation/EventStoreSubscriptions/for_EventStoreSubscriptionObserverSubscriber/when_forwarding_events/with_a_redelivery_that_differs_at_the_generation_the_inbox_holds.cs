// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_redelivery_that_differs_at_the_generation_the_inbox_holds : given.a_pinned_subscriber
{
    void Establish()
    {
        _definition = _definition with { GenerationDelivery = EventGenerationDelivery.Compatibility, EventTypes = [] };
        RegisterGenerations("Lobby", 1, 2);

        // The generation differs, and so does the content: the comparison at the common generation reports a content conflict.
        _appendResultFor = (@event, key, correlationId) => new(AppendResult.Failed(correlationId, [new AppendError("conflict")]))
        {
            Conflicts = [new(key, 7UL, new("event-type-1", 1), @event.EventType.Generation, @event.EventType.Generation == 1 ? IdempotencyConflictReason.Content : IdempotencyConflictReason.Generation)]
        };
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_advance_the_checkpoint() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_have_compared_at_the_generation_the_inbox_holds() => ForwardedEvents().Last().EventType.Generation.ShouldEqual((EventTypeGeneration)1);
}
