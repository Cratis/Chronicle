// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_redelivery_settled_after_an_erasure : given.a_pinned_subscriber
{
    void Establish()
    {
        _definition = _definition with { GenerationDelivery = EventGenerationDelivery.Compatibility, EventTypes = [] };
        RegisterGenerations("Lobby", 1, 2);

        // The inbox holds the copy under generation 1, and the comparison settles it after an erasure without verifying it.
        _appendResultFor = (@event, key, correlationId) => @event.EventType.Generation == 1
            ? new(AppendResult.Success(correlationId, 7UL), AppendOutcome.AlreadyAppendedAfterErasure)
            : new(AppendResult.Failed(correlationId, [new AppendError("generation differs")]))
            {
                Conflicts = [new(key, 7UL, new("event-type-1", 1), @event.EventType.Generation, IdempotencyConflictReason.Generation)]
            };
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_advance_the_checkpoint() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
