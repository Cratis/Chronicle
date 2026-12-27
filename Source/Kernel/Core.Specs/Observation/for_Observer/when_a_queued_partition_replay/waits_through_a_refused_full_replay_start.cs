// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class waits_through_a_refused_full_replay_start : a_partition_with_replay_requests
{
    Exception _error;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection };
        _eventStoreStorage.GenerationInitialization.GetReceipts().Returns(Task.FromResult<IReadOnlyList<GenerationInitializationReceipt>>(
            [new(new("orders"), GenerationInitializationStep.FloorVerified, "store", "evidence", new(Guid.NewGuid()), 1, DateTimeOffset.UtcNow)]));
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        var (request, job) = _starts.Single();
        HasOutstandingJobs(new JobState { Id = job, Status = JobStatus.Running, Type = typeof(ReplayObserverPartition), Request = request });
        await _observer.ReplayPartition(_partition);
    }

    async Task Because() => _error = await Catch.Exception(_observer.Replay);

    [Fact] void should_refuse_the_full_replay_start() => _error.ShouldBeOfExactType<GenerationInitializationReplayNotSupported>();

    [Fact] void should_not_start_another_partition_job() => _starts.Count.ShouldEqual(1);

    [Fact] void should_keep_the_queued_request() => _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);

    [Fact]
    async Task should_start_the_queued_replay_after_the_job_is_gone()
    {
        await _observer.RunWatchdogAsync();
        HasOutstandingJobs();
        await _observer.RunWatchdogAsync();

        _starts.Select(_ => _.Request.ToSequenceNumber).ShouldEqual(new[] { EventSequenceNumber.First, EventSequenceNumber.Max });
    }
}
