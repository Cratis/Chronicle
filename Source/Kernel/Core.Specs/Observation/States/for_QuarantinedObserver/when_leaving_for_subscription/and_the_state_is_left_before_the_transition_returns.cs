// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_QuarantinedObserver.when_leaving_for_subscription;

public class and_the_state_is_left_before_the_transition_returns : given.a_quarantined_observer_state
{
    bool _canTransitionToRoutingAfterTheLeave;
    bool _canTransitionToDisconnectedAfterTheLeave;

    void Establish() => _stateMachine
        .TransitionTo<Disconnected>()
        .Returns(async _ =>
        {
            await _state.OnLeave(_storedState);

            // The state machine runs queued transitions here and may quarantine the observer again on this instance.
            _canTransitionToRoutingAfterTheLeave = await _state.CanTransitionTo<Routing>(_storedState);
            _canTransitionToDisconnectedAfterTheLeave = await _state.CanTransitionTo<Disconnected>(_storedState);
        });

    Task Because() => _state.LeaveForSubscription();

    [Fact] void should_not_admit_a_queued_routing_request() => _canTransitionToRoutingAfterTheLeave.ShouldBeFalse();
    [Fact] void should_not_admit_a_queued_disconnect_request() => _canTransitionToDisconnectedAfterTheLeave.ShouldBeFalse();
}
