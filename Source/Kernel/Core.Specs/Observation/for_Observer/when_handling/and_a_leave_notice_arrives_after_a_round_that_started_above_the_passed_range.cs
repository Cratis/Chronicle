// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A partition job moved the cursor past Q@102, and the next observer-wide round started at the new cursor. The round never
/// read Q@102, so an ordinary-leave notice for it arriving after the round must still repair it.
/// </summary>
public class and_a_leave_notice_arrives_after_a_round_that_started_above_the_passed_range : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.PartitionFailed("P", 100UL, ["Failed handler"], string.Empty);
        await _observer.FailedPartitionRecovered("P", 103UL);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)110UL);
    }

    async Task Because()
    {
        await _observer.CatchUp();
        await _observer.CaughtUp(JobId.NotSet, 110UL, 110UL);
        _jobsManager.ClearReceivedCalls();
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 102UL, 102UL) { CheckPartitionJobAdvanceFor = [102UL] }]);
    }

    [Fact] void should_start_a_catch_up_for_the_passed_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == (Key)"Q" && request.FromSequenceNumber == (EventSequenceNumber)102UL));
}
