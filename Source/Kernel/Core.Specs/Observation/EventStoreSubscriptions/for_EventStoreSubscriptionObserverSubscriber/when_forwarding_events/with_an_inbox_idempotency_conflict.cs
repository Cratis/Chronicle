// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_inbox_idempotency_conflict : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish()
    {
        _events = [_events[0]];
        _appendResultFor = (@event, key, correlationId) => new(AppendResult.Failed(correlationId, [new AppendError("conflicting content")]))
        {
            Conflicts = [new(key, 1UL, @event.EventType, @event.EventType.Generation, IdempotencyConflictReason.Content)]
        };
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_acknowledge_the_source_event() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
