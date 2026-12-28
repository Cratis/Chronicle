// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.StateMachines;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.States.for_Routing.when_entering;

public class and_only_a_replaying_partition_has_unhandled_events : given.a_routing_state_with_a_failed_partition
{
    void Establish()
    {
        _observer.GetFailedPartitionKeys().Returns(Task.FromResult<IEnumerable<Key>>([]));
        _observer.HasFailedPartitions().Returns(false);
        _storedState.ReplayingPartitions.Add(_healthyPartition);
        _partitionsWithEventsBehind = [_healthyPartition];
    }

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_not_start_catch_up() => _observer.DidNotReceive().CatchUp();
    [Fact] void should_transition_to_observing_once() => _stateMachine.Received(1).TransitionTo<Observing>();
}
