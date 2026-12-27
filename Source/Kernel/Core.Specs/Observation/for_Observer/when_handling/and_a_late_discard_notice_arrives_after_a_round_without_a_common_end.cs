// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// An older server prepares steps without a common end. The furthest of them then says nothing about the other partitions beyond
/// the event that was last when the catch-up started, so a notice for a later event must still be repaired (#7339). Exactly one
/// catch-up may read the event after the notice: none would lose it, and two would deliver it twice.
/// </summary>
public class and_a_late_discard_notice_arrives_after_a_round_without_a_common_end : given.an_observer_with_skip_detection
{
    int _readersOfTheEvent;

    static bool ReadsTheEvent(object request) => request switch
    {
        CatchUpObserverPartitionRequest partition => partition.Key == (Key)"P" && partition.FromSequenceNumber <= 10UL,
        CatchUpObserverRequest observer => observer.FromEventSequenceNumber <= 10UL,
        _ => false
    };

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)9UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 0UL };
    }

    async Task Because()
    {
        await _observer.CatchUp();
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)12UL);
        await _observer.CaughtUp(JobId.NotSet, 12UL, 12UL);
        var startedBeforeTheNotice = StartedCatchUps().Count();

        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 10UL, 10UL)]);
        if (StartedCatchUps().Skip(startedBeforeTheNotice).OfType<CatchUpObserverPartitionRequest>().FirstOrDefault() is { } repair)
        {
            await _observer.PartitionCaughtUp("P", 10UL, 10UL, repair.OwnershipEpoch);
        }

        // Whatever the notice left for the observer-wide position is read by the next catch-up.
        await _observer.CatchUp();
        _readersOfTheEvent = StartedCatchUps().Skip(startedBeforeTheNotice).Count(ReadsTheEvent);
    }

    [Fact] void should_read_the_discarded_event_exactly_once_more() => _readersOfTheEvent.ShouldEqual(1);

    IEnumerable<object> StartedCatchUps() => _jobsManager.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IJobsManager.Start))
        .SelectMany(call => call.GetArguments())
        .Where(argument => argument is CatchUpObserverPartitionRequest or CatchUpObserverRequest)
        .Select(argument => argument!);
}
