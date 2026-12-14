// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The queue starts the observer-wide catch-up before it sends the discard notice. When the round already read and delivered
/// the range, a late notice for it must not start a second reader.
/// </summary>
public class and_a_late_discard_notice_arrives_after_the_round_read_the_range : given.an_observer_with_skip_detection
{
    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)110UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 0UL };
    }

    async Task Because()
    {
        await _observer.CatchUp();
        await _observer.CaughtUp(JobId.NotSet, 105UL, 105UL);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 101UL, 105UL)]);
    }

    [Fact] void should_not_start_a_second_reader_for_the_range() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
