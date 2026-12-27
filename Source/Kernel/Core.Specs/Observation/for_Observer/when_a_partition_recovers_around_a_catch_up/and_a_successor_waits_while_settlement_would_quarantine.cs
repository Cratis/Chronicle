// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_a_successor_waits_while_settlement_would_quarantine : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _partitionStartEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _partitionStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _successorLookupEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _successorFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);

    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(new Observers { WriteCoalescingInterval = 0, QuarantineOnFailedPartitionCount = 1 });
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>()).Returns(_ =>
        {
            _partitionStartEntered.TrySetResult();
            return _partitionStart.Task;
        });
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => LookupJobs());
        _jobsManager.GetOutstandingJobs().Returns(_ => LookupJobs());
        _jobsManager.GetUnfinishedJobs().Returns(_ => JobsAfterSuccessor());
    }

    async Task Because()
    {
        var conclusion = ConcludeWalk();
        var successor = Task.CompletedTask;
        try
        {
            await _partitionStartEntered.Task.WaitAsync(_timeout, TimeProvider.System);
            successor = StartSuccessor();
            await _successorLookupEntered.Task.WaitAsync(_timeout, TimeProvider.System);
        }
        finally
        {
            _partitionStart.TrySetResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown));
        }

        await Task.WhenAll(conclusion, successor).WaitAsync(_timeout, TimeProvider.System);
    }

    [Fact] void should_quarantine_after_the_conclusion_finishes() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);

    [Fact] void should_store_the_failure_at_the_start_of_the_skip() =>
        _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == (Key)Partition).EffectiveRetryStart.ShouldEqual((EventSequenceNumber)8UL);

    async Task StartSuccessor()
    {
        try
        {
            await _observer.CatchUp();
        }
        finally
        {
            _successorFinished.TrySetResult();
        }
    }

    Task<IImmutableList<JobState>> LookupJobs() => _successorLookupEntered.TrySetResult()
        ? Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty)
        : JobsAfterSuccessor();

    async Task<IImmutableList<JobState>> JobsAfterSuccessor()
    {
        // Quarantine's job cleanup cannot finish until the successor has left its acquisition.
        await _successorFinished.Task.WaitAsync(_timeout, TimeProvider.System);
        return ImmutableList<JobState>.Empty;
    }
}
