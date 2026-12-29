// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.States.for_Observing.when_entering;

public class with_a_healthy_partition_waiting_for_an_observer_of_all_events : given.an_observing_state_behind_with_a_failed_partition
{
    void Establish()
    {
        _observerDefinition = _observerDefinition with { EventTypes = [] };
        _definitionState.State.Returns(_observerDefinition);
        _subscription = _subscription with { EventTypes = [] };
        _storedState = _storedState with { SubscribesToAllEvents = true };
        WaitingAre(_failedPartition, "healthy");
    }

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_look_for_every_event_type() => _indexes.Received(1).GetFor(_observerKey, ObserverReaderScope.Wildcard);
    [Fact] void should_transition_back_to_routing() => _stateMachine.Received(1).TransitionTo<Routing>();
}
