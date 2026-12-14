// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A live delivery discarded while the observer-wide catch-up is preparing never rewinds the observer-wide cursor: the
/// discarded partition is repaired on its own, and a rewind would make the observer-wide read deliver other partitions twice (#6809).
/// </summary>
public class and_a_catch_up_is_preparing_and_another_partition_advanced_the_persisted_cursor : given.an_observer_with_skip_detection
{
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _catchUp;

    async Task Establish()
    {
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => _heldStart.Task);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 0UL };
        await _observer.PartitionFailed("P", 3UL, ["Failed handler"], string.Empty);
    }

    async Task Because()
    {
        _catchUp = _observer.CatchUp();
        await _observer.FailedPartitionRecovered("P", 10UL);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
    }

    void Destroy()
    {
        _heldStart.TrySetResult(Result<JobId, StartJobError>.Success(JobId.New()));
    }

    [Fact] void should_not_rewind_the_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldBeGreaterThan((EventSequenceNumber)5UL);
}
