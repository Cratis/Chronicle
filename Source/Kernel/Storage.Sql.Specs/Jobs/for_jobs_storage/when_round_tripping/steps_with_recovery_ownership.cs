// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.when_round_tripping;

public class steps_with_recovery_ownership : given.a_jobs_database
{
    readonly Guid _recoveryToken = Guid.NewGuid();
    readonly JobId _replayJobId = JobId.New();
    HandleEventsForPartitionState _partition;
    HandleEventsForPartitionState _olderPartition;
    HandleEventsForObserverState _observer;
    HandleEventsForObserverState _olderObserver;

    async Task Because()
    {
        _partition = await RoundTripStep(PartitionStep());
        _olderPartition = await RoundTripStep(PartitionStep(), "recoveryToken", "replayJobId");
        _observer = await RoundTripStep(ObserverStep());
        _olderObserver = await RoundTripStep(ObserverStep(), "replayJobId");
    }

    [Fact] void should_keep_the_recovery_token() => _partition.RecoveryToken.ShouldEqual(_recoveryToken);
    [Fact] void should_keep_the_replay_job_of_a_partition_step() => _partition.ReplayJobId.ShouldEqual(_replayJobId);
    [Fact] void should_keep_the_replay_job_of_an_observer_step() => _observer.ReplayJobId.ShouldEqual(_replayJobId);
    [Fact] void should_read_no_recovery_token_from_an_older_step() => _olderPartition.RecoveryToken.ShouldBeNull();
    [Fact] void should_read_no_replay_job_from_an_older_partition_step() => _olderPartition.ReplayJobId.ShouldBeNull();
    [Fact] void should_read_no_replay_job_from_an_older_observer_step() => _olderObserver.ReplayJobId.ShouldBeNull();

    HandleEventsForPartitionState PartitionStep() => new() { RecoveryToken = _recoveryToken, ReplayJobId = _replayJobId };

    HandleEventsForObserverState ObserverStep() => new() { ReplayJobId = _replayJobId };
}
