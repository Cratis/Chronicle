// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_and_the_replay_job_is_not_admitted : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    void Establish() => ReplayJobStartFails(StartJobError.NotAdmitted);

    Task Because() => _observer.ReplayPartition(_partition);

    [Fact] void should_not_leave_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_catch_up_from_the_held_back_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _heldBack));
}
