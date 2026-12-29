// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_claimed_while_routing_leaves_observing;

public class and_nothing_is_handled_meanwhile : given.a_catch_up_claimed_during_a_transition
{
    void Because() => ClaimWhileLeavingObserving(() => { });

    [Fact] void should_have_held_the_hook_that_leaves_observing() => _leavingWasHeld.ShouldBeTrue();
    [Fact] void should_have_been_writing_the_claim_when_the_hook_returned() => _grantWasBeingWritten.ShouldBeTrue();
    [Fact] void should_have_held_routing_when_the_write_completed() => _routingWasHeld.ShouldBeTrue();
    [Fact] void should_persist_the_claim() => _persistedEpoch.ShouldNotBeNull();
    [Fact] void should_hand_the_job_the_persisted_claim() => _epochHandedToJob.ShouldEqual(_persistedEpoch);
    [Fact] void should_let_the_job_register_its_scope() => _jobRegistered.ShouldBeTrue();
}
