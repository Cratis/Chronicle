// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The catch-up handled up to event 105, but not every step completed, so the step of this partition may have stopped before event 101.
/// </summary>
public class and_a_late_discard_notice_arrives_after_a_round_with_an_incomplete_step : given.an_observer_with_skip_detection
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
        await _observer.CaughtUp(JobId.NotSet, 105UL, EventSequenceNumber.Unavailable);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 101UL, 105UL)]);
    }

    [Fact] void should_catch_up_the_partition_from_the_discarded_event() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.FromSequenceNumber == 101UL));
}
