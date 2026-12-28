// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

public class and_the_partition_replay_stopped_during_preparation : given.an_observer
{
    static readonly Key _partition = "partition";
    static readonly EventType _newType = new("new-event", EventTypeGeneration.First);

    async Task Establish()
    {
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero);
        var job = new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 1 },
            StatusChanges =
            [
                new() { Status = JobStatus.PreparingSteps, Occurred = DateTimeOffset.UtcNow },
                new() { Status = JobStatus.Stopped, Occurred = DateTimeOffset.UtcNow }
            ]
        };
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                job.Request = call.Arg<ReplayObserverPartitionRequest>();
                return Task.FromResult(Result<JobId, StartJobError>.Success(job.Id));
            });
        await _observer.ReplayPartition(_partition);
        HasOutstandingJobs(job);
    }

    async Task Because()
    {
        await _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [_newType], SiloAddress.Zero, false);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] async Task should_replace_the_subscription() => (await _observer.GetSubscription()).EventTypes.ShouldContainOnly(_newType);
    [Fact] async Task should_release_the_orphaned_partition() => (await _observer.GetState()).ReplayingPartitions.ShouldNotContain(_partition);
}
