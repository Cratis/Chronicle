// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class through_both_casings_at_the_same_time : given.two_observers_of_one_source
{
    void Establish()
    {
        // The other observer delivers completely after the first has looked its key up and before it writes.
        var raced = false;
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(async call =>
        {
            var submitted = call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray();
            if (!raced)
            {
                raced = true;
                _writtenNameResult = await ForwardThrough(_writtenNameObserver);
            }

            return await _log.AppendManyWithIdentities(submitted);
        });
    }

    async Task Because() => _registeredNameResult = await ForwardThrough(_registeredNameObserver);

    [Fact] async Task should_store_one_event() => (await _log.GetTailSequenceNumber()).ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_forward_to_one_inbox() => (_inboxKeys.Count, _inboxKeys.Distinct().Count()).ShouldEqual((2, 1));
    [Fact] void should_acknowledge_through_the_registered_name() => _registeredNameResult.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_through_the_written_name() => _writtenNameResult.State.ShouldEqual(ObserverSubscriberState.Ok);
}
