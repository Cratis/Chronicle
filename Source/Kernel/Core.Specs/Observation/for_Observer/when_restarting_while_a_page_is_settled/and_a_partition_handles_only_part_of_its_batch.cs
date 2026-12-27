// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_a_partition_handles_only_part_of_its_batch : given.a_page_that_is_being_settled
{
    bool _ownedByFailureRecovery;

    protected override ObserverState PersistedObserverState => _writes.PersistedState;

    void Establish()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => Result<EventSequenceNumber, GetSequenceNumberError>.Success(_events.NextFrom(call.Arg<EventSequenceNumber>(), null)));
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [partition] = ObserverSubscriberResult.Ok(13UL),
                [other_partition] = ObserverSubscriberResult.Ok(11UL)
            }));
    }

    async Task Because()
    {
        var first = Append(10, partition);
        var handled = Append(11, other_partition);
        var unhandled = Append(12, other_partition);
        var last = Append(13, partition);
        await _observer.HandlePage([new(partition, [first, last]), new(other_partition, [handled, unhandled])]);
        _ownedByFailureRecovery = IsFailed(other_partition);
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<CatchingUpInFlight>();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_the_unhandled_event_once() => _receivedByHealthyClient.Count(_ => _ == (EventSequenceNumber)12UL).ShouldEqual(1);
    [Fact] void should_not_give_the_unhandled_event_to_failure_recovery() => _ownedByFailureRecovery.ShouldBeFalse();
}
