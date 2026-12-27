// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class receives_a_completion_without_an_epoch : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_only_settle_the_hold_when_the_job_is_gone(bool hasOutstandingJob, bool legacyReport)
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        var (request, job) = _starts[1];
        if (hasOutstandingJob)
        {
            HasOutstandingJobs(new JobState { Id = job, Status = JobStatus.Running, Type = typeof(ReplayObserverPartition), Request = request });
        }

        if (legacyReport) await _observer.PartitionReplayed(_partition, EventSequenceNumber.First);
        else await _observer.PartitionReplayed(_partition, EventSequenceNumber.First, EventSequenceNumber.First, [], null, job);

        _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
        await _observer.RunWatchdogAsync();

        _starts.Count.ShouldEqual(2);
        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);
        _stateStorage.State.ReplayingPartitions.Contains(_partition).ShouldEqual(hasOutstandingJob);
    }

    [Fact]
    public async Task should_release_the_hold_if_the_job_disappears_after_the_first_check()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        await Complete(0);
        var (request, job) = _starts[1];
        HasOutstandingJobs(new JobState { Id = job, Status = JobStatus.Running, Type = typeof(ReplayObserverPartition), Request = request });
        await _observer.PartitionReplayed(_partition, EventSequenceNumber.First);
        await _observer.RunWatchdogAsync();

        HasOutstandingJobs();
        await _observer.RunWatchdogAsync();

        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    }
}
