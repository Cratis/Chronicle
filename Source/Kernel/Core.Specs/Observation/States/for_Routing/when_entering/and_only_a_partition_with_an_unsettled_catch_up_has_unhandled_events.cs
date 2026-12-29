// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Routing.when_entering;

/// <summary>
/// Observer-wide catch-up skips such a partition, so starting one would do nothing and route again without end.
/// </summary>
public class and_only_a_partition_with_an_unsettled_catch_up_has_unhandled_events : given.a_routing_state_with_a_failed_partition
{
    void Establish() => _observer.HasFailedPartitions().Returns(false);

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_not_start_catch_up() => _observer.DidNotReceive().CatchUp();
    [Fact] void should_transition_to_observing() => _stateMachine.Received(1).TransitionTo<Observing>();
}
