// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// Events of one source batch that share correlation and causation are forwarded in one idempotent batch append, not one
/// append per event. Before batching this forwarded three single appends and no batch.
/// </summary>
public class with_events_sharing_a_correlation : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish() => ShareCorrelation();

    async Task Because() => _result = await Forward();

    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_last_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)44UL);
    [Fact] void should_append_one_batch() => BatchAppendCalls().ShouldEqual(1);
    [Fact] void should_not_append_single_events() => AppendCalls().ShouldEqual(0);
}
