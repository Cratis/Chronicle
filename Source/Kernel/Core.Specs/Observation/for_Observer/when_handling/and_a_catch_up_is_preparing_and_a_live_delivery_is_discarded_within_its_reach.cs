// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// While the observer-wide catch-up is preparing, it reads the discarded range itself. A partition catch-up started for that
/// range as well would deliver those events twice (#6809).
/// </summary>
public class and_a_catch_up_is_preparing_and_a_live_delivery_is_discarded_within_its_reach : given.an_observer_with_skip_detection
{
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _catchUp;
    bool _partitionCatchingUpWhilePreparing;
    bool _partitionCatchingUpAfterHandover;

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => _heldStart.Task);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 0UL };
    }

    async Task Because()
    {
        _catchUp = _observer.CatchUp();
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        _partitionCatchingUpWhilePreparing = _stateStorage.State.CatchingUpPartitions.Contains((Key)"Q");

        // The round ends before the discarded event: it was not read, so the repair has to start at it.
        await _observer.CaughtUp(JobId.NotSet, 2UL, 2UL);
        _heldStart.SetResult(Result<JobId, StartJobError>.Success(JobId.New()));
        await _catchUp;
        _partitionCatchingUpAfterHandover = _stateStorage.State.CatchingUpPartitions.Contains((Key)"Q");
    }

    [Fact] void should_not_start_a_partition_catch_up_while_the_observer_catch_up_is_preparing() => _partitionCatchingUpWhilePreparing.ShouldBeFalse();
    [Fact] void should_repair_the_range_once_the_round_handed_over_before_it() => _partitionCatchingUpAfterHandover.ShouldBeTrue();
    [Fact] void should_start_exactly_one_partition_job_for_the_range() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"Q")));
    [Fact] void should_start_that_job_at_the_discarded_event() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"Q") && _.FromSequenceNumber == (EventSequenceNumber)5UL));
}
