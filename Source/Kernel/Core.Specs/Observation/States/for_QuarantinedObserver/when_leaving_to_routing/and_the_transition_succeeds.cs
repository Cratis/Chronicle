// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_QuarantinedObserver.when_leaving_to_routing;

public class and_the_transition_succeeds : given.a_quarantined_observer_state
{
    bool _canTransitionToRoutingWhileLeaving;
    bool _canTransitionToRoutingAfterwards;
    bool _canTransitionToDisconnectedWhileLeaving;

    void Establish() => _stateMachine
        .TransitionTo<Routing>()
        .Returns(async _ =>
        {
            _canTransitionToRoutingWhileLeaving = await _state.CanTransitionTo<Routing>(_storedState);
            _canTransitionToDisconnectedWhileLeaving = await _state.CanTransitionTo<Disconnected>(_storedState);
        });

    async Task Because()
    {
        await _state.LeaveToRouting();
        _canTransitionToRoutingAfterwards = await _state.CanTransitionTo<Routing>(_storedState);
    }

    [Fact] void should_allow_transition_to_routing_while_leaving() => _canTransitionToRoutingWhileLeaving.ShouldBeTrue();
    [Fact] void should_not_allow_transition_to_disconnected_while_leaving() => _canTransitionToDisconnectedWhileLeaving.ShouldBeFalse();
    [Fact] void should_not_allow_transition_to_routing_afterwards() => _canTransitionToRoutingAfterwards.ShouldBeFalse();
}
