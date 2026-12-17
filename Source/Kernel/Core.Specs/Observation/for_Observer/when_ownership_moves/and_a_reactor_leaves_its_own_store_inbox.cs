// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_reactor_leaves_its_own_store_inbox : a_move_from_an_inbox
{
    [Fact] async Task should_start_the_current_namespace_at_the_tail() => (await _guarded.Get(_observerId)).NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
    [Fact] async Task should_start_the_other_namespace_at_the_tail() => (await _other.Get(_observerId)).NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
    [Fact] async Task should_not_resume_in_flight_catch_up_before_the_tail() => (await _other.Get(_observerId)).LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)100UL);
    [Fact] async Task should_claim_the_current_namespace() => (await _guarded.Get(_observerId)).Owner.ShouldEqual(EventSequenceId.Log);
    [Fact] async Task should_claim_the_other_namespace() => (await _other.Get(_observerId)).Owner.ShouldEqual(EventSequenceId.Log);
    [Fact] async Task should_not_create_state_in_the_empty_namespace() => (await _empty.GetAll()).ShouldBeEmpty();
}
