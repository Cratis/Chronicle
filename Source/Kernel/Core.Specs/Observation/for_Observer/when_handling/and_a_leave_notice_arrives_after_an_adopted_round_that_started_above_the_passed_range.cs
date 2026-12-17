// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A partition job moved the cursor past Q@102 and the observer adopted a running observer-wide job that reads from the new
/// cursor. That job never read Q@102, so its conclusion must not retire the passed range and a late notice still repairs it.
/// </summary>
public class and_a_leave_notice_arrives_after_an_adopted_round_that_started_above_the_passed_range : given.an_observer_with_skip_detection
{
    readonly JobId _adopted = JobId.New();
    PassedPartitionJobRange[] _passedAfterTheRound;

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.PartitionFailed("P", 100UL, ["Failed handler"], string.Empty);
        await _observer.FailedPartitionRecovered("P", 103UL);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)110UL);
        HasOutstandingJobs(new JobState
        {
            Id = _adopted,
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, 104UL, [event_type])
        });
        _jobStepStorage.GetForJob(_adopted, Arg.Any<JobStepStatus[]>()).Returns(
            Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(new HandleEventsForObserverState())));
    }

    async Task Because()
    {
        await _observer.CatchUp();
        await _observer.CaughtUp(_adopted, 110UL, 110UL);
        _passedAfterTheRound = [.. _stateStorage.State.PassedByPartitionJobs ?? []];
        _jobsManager.ClearReceivedCalls();
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 102UL, 102UL) { CheckPartitionJobAdvanceFor = [102UL] }]);
    }

    [Fact] void should_keep_the_range_the_adopted_round_did_not_read() => _passedAfterTheRound.ShouldContain(_ => _.From == (EventSequenceNumber)102UL);
    [Fact] void should_start_a_catch_up_for_the_passed_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == (Key)"Q" && request.FromSequenceNumber == (EventSequenceNumber)102UL));
}
