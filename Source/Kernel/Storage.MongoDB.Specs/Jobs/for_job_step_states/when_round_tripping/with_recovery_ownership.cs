// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Jobs.for_job_step_states.when_round_tripping;

public class with_recovery_ownership : Specification
{
    readonly Guid _recoveryToken = Guid.NewGuid();
    readonly JobId _replayJobId = JobId.New();
    HandleEventsForPartitionState _partition;
    HandleEventsForPartitionState _olderPartition;
    HandleEventsForObserverState _observer;
    HandleEventsForObserverState _olderObserver;

    void Establish() => SpecSerializationSetup.Initialize();

    void Because()
    {
        var partition = new HandleEventsForPartitionState { Id = Identifier(), RecoveryToken = _recoveryToken, ReplayJobId = _replayJobId };
        var observer = new HandleEventsForObserverState { Id = Identifier(), ReplayJobId = _replayJobId };

        _partition = RoundTrip(partition);
        _olderPartition = RoundTrip(partition, "recoveryToken", "replayJobId");
        _observer = RoundTrip(observer);
        _olderObserver = RoundTrip(observer, "replayJobId");
    }

    [Fact] void should_keep_the_recovery_token() => _partition.RecoveryToken.ShouldEqual(_recoveryToken);
    [Fact] void should_keep_the_replay_job_of_a_partition_step() => _partition.ReplayJobId.ShouldEqual(_replayJobId);
    [Fact] void should_keep_the_replay_job_of_an_observer_step() => _observer.ReplayJobId.ShouldEqual(_replayJobId);
    [Fact] void should_read_no_recovery_token_from_an_older_step() => _olderPartition.RecoveryToken.ShouldBeNull();
    [Fact] void should_read_no_replay_job_from_an_older_partition_step() => _olderPartition.ReplayJobId.ShouldBeNull();
    [Fact] void should_read_no_replay_job_from_an_older_observer_step() => _olderObserver.ReplayJobId.ShouldBeNull();

    static JobStepIdentifier Identifier() => new(JobId.New(), JobStepId.New());

    static TState RoundTrip<TState>(TState state, params string[] missing)
        where TState : JobStepState
    {
        var document = state.ToBsonDocument();
        foreach (var name in missing)
        {
            document.Contains(name).ShouldBeTrue();
            document.Remove(name);
        }

        return BsonSerializer.Deserialize<TState>(document.ToBson());
    }
}
