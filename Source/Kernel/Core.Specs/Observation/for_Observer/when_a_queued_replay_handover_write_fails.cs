// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A predecessor cannot report success while its queued successor's handover still needs to be stored.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_queued_replay_handover_write_fails : given.an_observer_with_its_jobs
{
    /// <summary>
    /// The observer snapshot writer whose handover writes can fail.
    /// </summary>
    readonly IStorage<ObserverState> _snapshot = Substitute.For<IStorage<ObserverState>, IStorageStats>();

    /// <summary>
    /// Initializes a new instance of the <see cref="when_a_queued_replay_handover_write_fails"/> class.
    /// </summary>
    public when_a_queued_replay_handover_write_fails()
    {
        _snapshot.State = ObserverState.Empty;
        ((IStorageStats)_snapshot).Stats.Returns(new TestStorageStats());
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshot : null!;
    }

    /// <summary>
    /// Reports the write failure even on a repeated completion, but ignores the old report after the watchdog starts the successor.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_not_acknowledge_completion_until_handover_is_saved()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        EventSequenceNumber through = 9UL;
        _events.Append(through.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(10UL);
        var predecessor = JobId.New();
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(predecessor)), Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        await _observer.ReplayPartitionTo(partition, through);
        var epoch = StartedRequests<ReplayObserverPartitionRequest>().Single().OwnershipEpoch;
        epoch.ShouldNotBeNull();
        await _observer.ReplayPartitionTo(partition, through);
        _jobsManager.ClearReceivedCalls();
        _snapshot.WriteStateAsync().Returns(_ => Task.FromException(new InvalidOperationException("handover write failed")));

        (await Cratis.Specifications.Catch.Exception(ReportCompletion)).ShouldBeOfExactType<InvalidOperationException>();
        (await Cratis.Specifications.Catch.Exception(ReportCompletion)).ShouldBeOfExactType<InvalidOperationException>();
        StartedRequests<ReplayObserverPartitionRequest>().ShouldBeEmpty();

        _snapshot.WriteStateAsync().Returns(Task.CompletedTask);
        await _observer.RunWatchdogAsync();
        await ReportCompletion();
        StartedRequests<ReplayObserverPartitionRequest>().Single().ToSequenceNumber.ShouldEqual(through);
        _stateStorage.State.ReplayingPartitions.ShouldContain(partition);

        Task ReportCompletion() => _observer.PartitionReplayed(partition, through, through, [], epoch, predecessor);
    }
}
