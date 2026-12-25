// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.States.for_Observing.when_entering;

public class with_a_failed_partition_and_a_tail_before_the_position : given.an_observing_state_behind_with_a_failed_partition
{
    void Establish() => _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)4UL);

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_not_read_the_key_index() => _indexes.DidNotReceive().GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>());
    [Fact] void should_stay_in_observing() => _stateMachine.DidNotReceive().TransitionTo<Routing>();
}
