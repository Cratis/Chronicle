// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Observing.when_entering;

public class with_a_failed_partition_and_a_key_index_that_cannot_be_read : given.an_observing_state_behind_with_a_failed_partition
{
    void Establish() => _index.GetKeys(5UL).Returns(_ => throw new KeyIndexUnavailable());

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_look_for_healthy_partitions() => _index.Received(1).GetKeys(5UL);
    [Fact] void should_stay_in_observing() => _stateMachine.DidNotReceive().TransitionTo<Routing>();

    sealed class KeyIndexUnavailable() : Exception("The key index is unavailable.");
}
