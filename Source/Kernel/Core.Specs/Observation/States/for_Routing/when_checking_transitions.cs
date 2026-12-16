// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.States.for_Routing;

public class when_checking_transitions : given.a_routing_state
{
    bool _canTransitionToQuarantined;

    async Task Because() => _canTransitionToQuarantined = await _state.CanTransitionTo<QuarantinedObserver>(_storedState);

    [Fact] void should_allow_transition_to_quarantine() => _canTransitionToQuarantined.ShouldBeTrue();
}
