// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A handover lands while the discard repair is writing state for one partition. After the handover repairs the other
/// partition, the original repair loop must not start it a second time.
/// </summary>
public class and_the_deferral_write_is_in_flight_while_a_handover_lands : given.an_observer_with_skip_detection
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    readonly given.blockable_observer_state_write _write = new();
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _catchUpStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _firstPartitionStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirstPartitionStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _secondPartitionStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public and_the_deferral_write_is_in_flight_while_a_handover_lands() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish()
    {
        var started = new List<JobState>();
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(async call =>
            {
                var request = call.Arg<CatchUpObserverPartitionRequest>();
                var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = request };
                started.Add(job);
                HasOutstandingJobs([.. started]);

                if (request.Key.Equals((Key)"P") && _firstPartitionStart.TrySetResult())
                {
                    await _releaseFirstPartitionStart.Task;
                }
                else if (request.Key.Equals((Key)"Q"))
                {
                    _secondPartitionStarted.TrySetResult();
                }

                return Result<JobId, StartJobError>.Success(job.Id);
            });
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ =>
            {
                _catchUpStarted.TrySetResult();
                return _heldStart.Task;
            });
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(8UL, Arg.Any<IEnumerable<EventType>>(), (Key)"Q")
            .Returns(GetSequenceNumberError.NotFound);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL };
    }

    Task Because()
    {
        // Like Orleans turns, these calls can interleave at awaits but cannot run simultaneously.
        var grainTurns = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
        return Task.Factory.StartNew(PerformScenario, CancellationToken.None, TaskCreationOptions.None, grainTurns).Unwrap();
    }

    async Task PerformScenario()
    {
        var catchUp = _observer.CatchUp();
        try
        {
            // The round has stamped its request and is waiting for its job to start: preparation is under way.
            await _catchUpStarted.Task.WaitAsync(_timeout, TimeProvider.System);

            // The first write stores the discard notice itself. The one to hold is the write of P's repair.
            _write.PassBeforeBlocking = 1;
            _write.Block = true;
            var discard = _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 5UL, 5UL), new DiscardedLiveDelivery("Q", 7UL, 7UL)]);
            await _write.Writing.Task.WaitAsync(_timeout, TimeProvider.System);
            _write.Block = false;

            // The handover applies the round's position while P's write is in flight. Its repair cannot write until P's write finishes.
            var handover = _observer.CaughtUp(JobId.NotSet, 2UL, 2UL);
            _write.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
            _write.Release.SetResult();
            await Task.WhenAll(_firstPartitionStart.Task, _secondPartitionStarted.Task).WaitAsync(_timeout, TimeProvider.System);
            await handover.WaitAsync(_timeout, TimeProvider.System);

            // Keep the original loop at P until Q finishes, so Q's job hold cannot mask a second start from the stale snapshot.
            await _observer.PartitionCaughtUp("Q", 7UL, 7UL).WaitAsync(_timeout, TimeProvider.System);
            _releaseFirstPartitionStart.SetResult();
            await discard.WaitAsync(_timeout, TimeProvider.System);
        }
        finally
        {
            _write.Release.TrySetResult();
            _releaseFirstPartitionStart.TrySetResult();
            _heldStart.TrySetResult(Result<JobId, StartJobError>.Success(JobId.New()));
            await catchUp.WaitAsync(_timeout, TimeProvider.System);
        }
    }

    [Fact] void should_start_the_partition_exactly_once() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"Q")));
}
