// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using NSubstitute.Core;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// While the deferral's state write for one partition is in flight, an accepted handover repairs the other partition. The
/// original repair loop must not then start that partition a second time.
/// </summary>
public class and_the_deferral_write_is_in_flight_while_a_handover_lands : given.an_observer_with_skip_detection
{
    readonly given.blockable_observer_state_write _write = new();
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _partitionStartGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _catchUp;
    Task _discard;

    public and_the_deferral_write_is_in_flight_while_a_handover_lands() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        var started = new List<JobState>();
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(async call =>
            {
                var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = call.Arg<CatchUpObserverPartitionRequest>() };
                started.Add(job);
                HasOutstandingJobs([.. started]);

                // The start is slow: the partition is not yet recorded as owned while it is awaited.
                await _partitionStartGate.Task;
                return Result<JobId, StartJobError>.Success(job.Id);
            });
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => _heldStart.Task);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL };
    }

    async Task Because()
    {
        _catchUp = _observer.CatchUp();

        // The round has stamped its request and is waiting for its job to start: preparation is under way.
        var waited = 0;
        while (!_jobsManager.ReceivedCalls().Any(_ => _.GetMethodInfo().Name == nameof(IJobsManager.Start)) && waited++ < 200)
        {
            await Task.Delay(50);
        }

        _write.Block = true;
        _discard = _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 5UL, 5UL), new DiscardedLiveDelivery("Q", 7UL, 7UL)]);
        await _write.Writing.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _write.Block = false;

        // The round ends before both ranges: the handover repairs them while the first repair loop is still awaiting its write.
        var handover = _observer.CaughtUp(JobId.NotSet, 2UL, 2UL);
        await Task.Delay(500);
        _write.Release.SetResult();
        await Task.Delay(500);
        _partitionStartGate.SetResult();
        await Task.WhenAll(_discard, handover).WaitAsync(TimeSpan.FromSeconds(20), TimeProvider.System);
        _heldStart.TrySetResult(Result<JobId, StartJobError>.Success(JobId.New()));
        await _catchUp;
    }

    [Fact] void should_start_the_partition_exactly_once() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"Q")));
}
