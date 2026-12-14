// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A live delivery discarded while the observer-wide catch-up is preparing is left to that catch-up, but the rewind must be
/// persisted: if the catch-up fails and the silo restarts, recovery must not resume beyond the undelivered range.
/// </summary>
public class and_a_catch_up_is_preparing_and_another_partition_advanced_the_persisted_cursor : given.an_observer_with_skip_detection
{
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _catchUp;
    int _writesBeforeDiscard;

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
        _writesBeforeDiscard = _storageStats.Writes;
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
    }

    void Destroy()
    {
        _heldStart.TrySetResult(Result<JobId, StartJobError>.Success(JobId.New()));
    }

    [Fact] void should_rewind_to_the_discarded_range() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_persist_the_rewind() => _storageStats.Writes.ShouldBeGreaterThan(_writesBeforeDiscard);
}
