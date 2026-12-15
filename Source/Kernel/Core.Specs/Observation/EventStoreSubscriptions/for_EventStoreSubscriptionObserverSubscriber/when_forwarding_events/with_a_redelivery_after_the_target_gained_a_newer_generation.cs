// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_redelivery_after_the_target_gained_a_newer_generation : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish()
    {
        _events = [_events[0]];
        _appendResultFor = (@event, key, correlationId) => new(AppendResult.Failed(correlationId, [new AppendError("generation differs")]))
        {
            Conflicts = [new(key, 7UL, @event.EventType, @event.EventType.Generation, IdempotencyConflictReason.Generation)]
        };
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_treat_the_event_as_already_forwarded() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_source_event() => _result.LastSuccessfulObservation.ShouldEqual(_events[0].Context.SequenceNumber);
}
