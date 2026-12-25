// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class through_both_casings_one_after_the_other : given.two_observers_of_one_source
{
    async Task Because()
    {
        _writtenNameResult = await ForwardThrough(_writtenNameObserver);
        _registeredNameResult = await ForwardThrough(_registeredNameObserver);
    }

    [Fact] async Task should_store_one_event() => (await _log.GetTailSequenceNumber()).ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_forward_to_one_inbox() => (_inboxKeys.Count, _inboxKeys.Distinct().Count()).ShouldEqual((2, 1));
    [Fact] void should_acknowledge_through_the_registered_name() => _registeredNameResult.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_through_the_written_name() => _writtenNameResult.State.ShouldEqual(ObserverSubscriberState.Ok);
}
