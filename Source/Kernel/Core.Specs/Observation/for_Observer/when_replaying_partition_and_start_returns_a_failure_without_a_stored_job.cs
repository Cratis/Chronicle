// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_and_start_returns_a_failure_without_a_stored_job : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    void Establish() => ReplayJobStartFails(StartJobError.Unknown, _ =>
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 99UL, NextEventSequenceNumber = 100UL });

    Task Because() => _observer.ReplayPartition(_partition);

    [Fact] void should_release_the_hold() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_catch_up_from_the_captured_held_back_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _heldBack));
}
