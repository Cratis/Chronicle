// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_claimed_while_routing_leaves_observing;

public class and_an_event_is_handled_meanwhile : given.a_catch_up_claimed_during_a_transition
{
    void Because() => ClaimWhileLeavingObserving(() =>
        _turns.Complete(_turns.Call(() => _observer.PartitionCaughtUp("other-partition", 7UL))));

    [Fact] void should_hand_the_job_the_persisted_claim() => _epochHandedToJob.ShouldEqual(_persistedEpoch);
    [Fact] void should_let_the_job_register_its_scope() => _jobRegistered.ShouldBeTrue();
    [Fact] void should_keep_what_was_handled() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)7UL);
}
