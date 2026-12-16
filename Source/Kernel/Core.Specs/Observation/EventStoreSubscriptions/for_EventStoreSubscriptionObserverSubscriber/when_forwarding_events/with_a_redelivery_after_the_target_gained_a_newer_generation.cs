// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_redelivery_after_the_target_gained_a_newer_generation : given.a_pinned_subscriber
{
    void Establish()
    {
        _definition = _definition with { GenerationDelivery = EventGenerationDelivery.Compatibility, EventTypes = [] };
        RegisterGenerations("Lobby", 1, 2);

        // The inbox holds the copy under generation 1: appended before the target registered generation 2.
        _appendResultFor = (@event, key, correlationId) => @event.EventType.Generation == 1
            ? new(AppendResult.Success(correlationId, 7UL), AppendOutcome.AlreadyAppended)
            : new(AppendResult.Failed(correlationId, [new AppendError("generation differs")]))
            {
                Conflicts = [new(key, 7UL, new("event-type-1", 1), @event.EventType.Generation, IdempotencyConflictReason.Generation)]
            };
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_treat_the_event_as_already_forwarded() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_source_event() => _result.LastSuccessfulObservation.ShouldEqual(_events[0].Context.SequenceNumber);
    [Fact] void should_compare_again_at_the_generation_the_inbox_holds() => ForwardedEvents().Last().EventType.Generation.ShouldEqual((EventTypeGeneration)1);
    [Fact] void should_append_with_the_same_key_both_times() => ForwardingKeys().Distinct().Count().ShouldEqual(1);
}
