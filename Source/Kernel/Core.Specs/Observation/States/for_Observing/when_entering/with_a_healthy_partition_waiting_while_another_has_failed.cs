// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Observing.when_entering;

public class with_a_healthy_partition_waiting_while_another_has_failed : given.an_observing_state_behind_with_a_failed_partition
{
    void Establish() => WaitingAre(_failedPartition, "healthy");

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_transition_back_to_routing() => _stateMachine.Received(1).TransitionTo<Routing>();
}
