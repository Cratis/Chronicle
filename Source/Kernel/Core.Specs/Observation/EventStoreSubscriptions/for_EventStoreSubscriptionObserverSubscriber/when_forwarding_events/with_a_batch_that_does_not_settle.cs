// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// A batch that fails as a whole says nothing about which event failed. The events are then forwarded one at a time, so
/// the observer is acknowledged exactly up to the last event that landed.
/// </summary>
public class with_a_batch_that_does_not_settle : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish()
    {
        ShareCorrelation();
        _appendManyResultFor = (_, correlationId) => new(new AppendManyResult { CorrelationId = correlationId, Errors = [new AppendError("batch failed")] });
        _appendResultFor = (@event, _, correlationId) => @event.EventType.Id == (EventTypeId)"event-type-2"
            ? new(AppendResult.Failed(correlationId, new ConcurrencyViolation("source-1", 1UL, 2UL)))
            : new(AppendResult.Success(correlationId, 1UL));
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_acknowledge_only_the_event_that_landed() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_try_the_batch_once() => BatchAppendCalls().ShouldEqual(1);
    [Fact] void should_settle_event_by_event_up_to_the_failure() => AppendCalls().ShouldEqual(2);
}
