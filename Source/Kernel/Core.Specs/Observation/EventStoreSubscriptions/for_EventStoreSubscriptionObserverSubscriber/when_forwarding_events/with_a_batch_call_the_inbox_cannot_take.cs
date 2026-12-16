// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// During a rolling upgrade an older inbox silo cannot decode the batch call. Forwarding must not stall: the events are
/// forwarded one at a time with the same keys.
/// </summary>
public class with_a_batch_call_the_inbox_cannot_take : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish()
    {
        ShareCorrelation();
        _appendManyResultFor = (_, _) => throw new InvalidOperationException("The inbox silo does not know the batch call.");
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_last_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)44UL);
    [Fact] void should_forward_every_event_one_at_a_time() => AppendCalls().ShouldEqual(3);
}
