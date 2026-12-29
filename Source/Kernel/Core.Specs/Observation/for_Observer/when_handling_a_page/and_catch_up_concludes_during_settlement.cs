// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_catch_up_concludes_during_settlement : given.a_page_that_is_being_settled
{
    EventSequenceNumber _nextStoredByCatchUp = EventSequenceNumber.Unavailable;
    bool _concluded;

    void Establish()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => Result<EventSequenceNumber, GetSequenceNumberError>.Success(_events.NextFrom(call.Arg<EventSequenceNumber>(), null)));
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [partition] = ObserverSubscriberResult.Ok(12UL),
                [other_partition] = ObserverSubscriberResult.Ok(11UL)
            }));
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(async _ =>
        {
            var inFlight = _writes.PersistedState.InFlightPartitions;
            if (!_concluded && inFlight.Contains(other_partition) && !inFlight.Contains(partition))
            {
                _concluded = true;
                await _observer.CaughtUp(JobId.New(), 9UL, EventSequenceNumber.Unavailable);
                _nextStoredByCatchUp = _writes.PersistedState.NextEventSequenceNumber;
            }

            return _observersConfig;
        });
    }

    async Task Because()
    {
        var first = Append(10, partition);
        var second = Append(11, other_partition);
        var last = Append(12, partition);
        _jobsManager.ClearReceivedCalls();
        await _observer.HandlePage([new(partition, [first, last]), new(other_partition, [second])]);
    }

    [Fact] void should_store_the_position_of_the_unsettled_partition() => _nextStoredByCatchUp.ShouldEqual((EventSequenceNumber)11UL);
    [Fact] void should_not_start_catch_up_to_deliver_the_page_again() =>
        (StartedRequests<CatchUpObserverRequest>().Length + StartedRequests<CatchUpObserverPartitionRequest>().Length).ShouldEqual(0);
}
