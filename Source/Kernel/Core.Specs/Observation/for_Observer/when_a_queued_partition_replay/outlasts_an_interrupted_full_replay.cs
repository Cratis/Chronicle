// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class outlasts_an_interrupted_full_replay : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_run_after_the_full_replay_is_released(bool cancelled)
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        var job = JobId.New();
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(job)));
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        (await _observer.Replay()).ShouldEqual(job);

        if (cancelled) await _observer.ReplayCancelled(null, job);
        else await _observer.ReleaseRefusedReplay(null, job);

        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);
        await _observer.RunWatchdogAsync();
        _starts.Select(_ => _.Request.ToSequenceNumber).ShouldEqual(new[] { EventSequenceNumber.First, EventSequenceNumber.Max });
    }
}
