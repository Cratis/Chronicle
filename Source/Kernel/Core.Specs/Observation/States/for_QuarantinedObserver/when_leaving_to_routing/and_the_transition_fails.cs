// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_QuarantinedObserver.when_leaving_to_routing;

public class and_the_transition_fails : given.a_quarantined_observer_state
{
    Exception _error;
    bool _canTransitionToRoutingWhileLeaving;
    bool _canTransitionToRoutingAfterwards;

    void Establish() => _stateMachine
        .TransitionTo<Routing>()
        .Returns<Task>(async _ =>
        {
            _canTransitionToRoutingWhileLeaving = await _state.CanTransitionTo<Routing>(_storedState);
            throw new InvalidOperationException("Transition failed");
        });

    async Task Because()
    {
        _error = await Catch.Exception(_state.LeaveToRouting);
        _canTransitionToRoutingAfterwards = await _state.CanTransitionTo<Routing>(_storedState);
    }

    [Fact] void should_throw_the_failure() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_allow_transition_to_routing_while_leaving() => _canTransitionToRoutingWhileLeaving.ShouldBeTrue();
    [Fact] void should_not_allow_transition_to_routing_afterwards() => _canTransitionToRoutingAfterwards.ShouldBeFalse();
}
