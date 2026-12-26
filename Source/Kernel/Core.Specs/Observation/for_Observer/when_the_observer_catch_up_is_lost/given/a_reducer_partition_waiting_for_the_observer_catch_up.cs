// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using FailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

/// <summary>
/// A reducer whose partition waits for a catch-up of the observer that is about to be lost.
/// </summary>
public class a_reducer_partition_waiting_for_the_observer_catch_up : a_partition_waiting_for_the_observer_catch_up
{
    protected static readonly ReadModelIdentifier _readModel = "the-read-model";
    protected readonly List<JobState> _jobs = [];
    protected readonly for_Observer.given.RecordingObserverLogger _log = new();
    protected ReducerDefinition _reducer;
    protected ISink _sink;

    /// <summary>
    /// Gets whether live delivery has moved the shared cursor past the waiting event.
    /// </summary>
    protected virtual bool CursorHasMoved => true;

    protected override ILogger<Observer> CreateLogger() => _log;

    protected IEnumerable<ReplayObserverPartitionRequest> Replays => _jobsManager.ReceivedCalls()
        .SelectMany(_ => _.GetArguments())
        .OfType<ReplayObserverPartitionRequest>()
        .Where(_ => _.Key == _waitingPartition);

    protected IEnumerable<string> DoubleCountWarnings => _log.Warnings.Where(_ => _.Contains("counted twice", StringComparison.Ordinal));

    protected ObserverState Stored => _stateStorage.State;

    protected IEnumerable<PartitionClaim> Claims => (Stored.PartitionClaims ?? []).Where(_ => _.Partition == _waitingPartition);

    protected IEnumerable<FailedPartition> Failed => _failedPartitionsStorage.State.Partitions.Where(_ => _.Partition == _waitingPartition);

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer, EventTypes = [event_type] };
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.PartitionRebuild, 1)], 0, 0));
        _reducer = new(_observerId.Value, EventSequenceId.Log, [], _readModel, true, []);
        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(_ => Task.FromResult(_reducer));
        _eventStoreStorage.Reducers.GetAll().Returns(_ => Task.FromResult<IEnumerable<ReducerDefinition>>([_reducer]));
        _sink = Substitute.For<ISink>();
        _sink.SupportsIsolatedReplace.Returns(true);
        ReadModelIsAt(LastHandledPosition.At(_waitingEvent));
        _eventStoreNamespaceStorage.Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(_ => Task.FromResult(_sink));
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_jobs.ToImmutableList())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call => Result<JobId, StartJobError>.Success(StoreJob(call.Arg<ReplayObserverPartitionRequest>())));
        if (CursorHasMoved) await DeliverLaterEventOfAnotherPartition();
    }

    protected void ReadModelIsAt(LastHandledPosition position) => _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(Task.FromResult(position));

    protected void ReplayIsNotAdmitted() =>
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Failed(StartJobError.NotAdmitted));

    protected void GivenJobStatus(JobStatus status) => _jobs[0].Status = status;

    /// <summary>
    /// Fires the timers often enough for the settling to run the retries it asks for.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task SettleAgain()
    {
        for (var pass = 0; pass < 3; pass++) await _silo.TimerRegistry.FireAllAsync();
    }

    protected JobId StoreJob(ReplayObserverPartitionRequest request)
    {
        var job = new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Created = DateTimeOffset.UtcNow,
            Request = request,
            StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }, new() { Status = JobStatus.Running, Occurred = DateTimeOffset.UtcNow }]
        };
        _jobs.Add(job);
        return job.Id;
    }
}
