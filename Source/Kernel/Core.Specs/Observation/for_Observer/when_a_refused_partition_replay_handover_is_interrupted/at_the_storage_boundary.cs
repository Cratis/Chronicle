// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_refused_partition_replay_handover_is_interrupted;

public class at_the_storage_boundary : given.an_observer_with_events_held_back_during_partition_replay
{
    Task Because() => InterruptHandover();

    [Fact] void should_have_a_durable_hold_or_failure_for_the_partition() =>
        (PersistedObserverState.ReplayingPartitions.Contains(_partition) ||
         PersistedObserverState.CatchingUpPartitions.Contains(_partition) ||
         FailureWasPersistedAtHandover).ShouldBeTrue();
}
