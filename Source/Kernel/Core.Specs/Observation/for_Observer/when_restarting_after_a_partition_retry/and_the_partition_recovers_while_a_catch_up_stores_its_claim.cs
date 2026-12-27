// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

/// <summary>
/// The recovery is stored and only has to read what the partition handled. That read finishes while the catch-up stores its claim.
/// </summary>
public class and_the_partition_recovers_while_a_catch_up_stores_its_claim : an_observer_with_its_jobs
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    static readonly EventSequenceNumber _lastRecovered = 43UL;
    readonly blockable_observer_state_write _write = new();
    readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    RetryFailedPartitionRequest _retry;
    Task? _recovery;
    bool _recoveredDuringTheWrite;

    public and_the_partition_recovers_while_a_catch_up_stores_its_claim() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        _events.Append(_lastRecovered.Value, partition.Value.ToString()!);
        await _observer.TryStartRecoverJobForFailedPartition(partition);
        _retry = StartedRequests<RetryFailedPartitionRequest>().Single();
        _jobsManager.ClearReceivedCalls();
        ReadEventRanges(() =>
        {
            _reading.TrySetResult();
            return _releaseRead.Task;
        });
        _eventSequence.GetTailSequenceNumber().Returns(async _ =>
        {
            // The admission of the catch-up reads the tail as well, before the jobs are looked up. The claim is stored after the second read.
            if (_recovery is null && _jobsManager.ReceivedCalls().Any())
            {
                _recovery = _observer.FailedPartitionRecovered(partition, _lastRecovered, _lastRecovered, _retry.EpisodeId, _retry.DeferralId, _retry.FromSequenceNumber, _retry.RecoveryToken);
                await _reading.Task.WaitAsync(_timeout, TimeProvider.System);
                _write.Block = true;
            }

            return _events.Tail;
        });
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
        await _write.Writing.Task.WaitAsync(_timeout, TimeProvider.System);
        _releaseRead.SetResult();
        for (var turn = 0; turn < 1000 && !HasMovedPastTheRecoveredEvents(); turn++)
        {
            await Task.Yield();
        }

        _recoveredDuringTheWrite = HasMovedPastTheRecoveredEvents();
        _write.Release.SetResult();
        await Task.WhenAll(catchUp, _recovery!).WaitAsync(_timeout, TimeProvider.System);
    }

    bool HasMovedPastTheRecoveredEvents() => _stateStorage.State.NextEventSequenceNumber == _lastRecovered.Next();

    [Fact] void should_have_recovered_during_the_write() => _recoveredDuringTheWrite.ShouldBeTrue();
    [Fact] void should_start_after_what_the_partition_recovered() => StartedRequests<CatchUpObserverRequest>().Single().FromEventSequenceNumber.ShouldEqual(_lastRecovered.Next());
}
