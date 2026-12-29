// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_the_second_partition_disconnects : given.a_page_that_is_being_settled
{
    protected override ObserverState PersistedObserverState => _writes.PersistedState;

    void Establish()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => Result<EventSequenceNumber, GetSequenceNumberError>.Success(_events.NextFrom(call.Arg<EventSequenceNumber>(), null)));
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [partition] = ObserverSubscriberResult.Ok(12UL),
                [other_partition] = ObserverSubscriberResult.Disconnected()
            }));
    }

    async Task Because()
    {
        var first = Append(10, partition);
        var disconnected = Append(11, other_partition);
        var last = Append(12, partition);
        await _observer.HandlePage([new(partition, [first, last]), new(other_partition, [disconnected])]);
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<CatchingUpInFlight>();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_the_event_the_disconnected_subscriber_did_not_handle() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(11));
}
