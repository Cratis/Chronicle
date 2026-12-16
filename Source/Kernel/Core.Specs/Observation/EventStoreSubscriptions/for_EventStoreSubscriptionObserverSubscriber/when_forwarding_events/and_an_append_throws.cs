// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class and_an_append_throws : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result = null!;

    void Establish() => _appendResultFor = (@event, _, correlationId) => @event.EventType.Id == (EventTypeId)"event-type-2"
        ? throw new InvalidOperationException("append threw")
        : new(AppendResult.Success(correlationId, 1UL));

    async Task Because() => _result = await Forward();

    [Fact] void should_retry() => _result.FailurePolicy.ShouldEqual(WebhookDeliveryFailurePolicy.Retry);
    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_acknowledge_only_the_forwarded_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_not_attempt_later_events() => AppendCalls().ShouldEqual(2);
}
