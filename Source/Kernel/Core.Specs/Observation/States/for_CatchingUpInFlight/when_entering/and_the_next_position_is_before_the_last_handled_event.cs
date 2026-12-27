// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.States.for_CatchingUpInFlight.when_entering;

public class and_the_next_position_is_before_the_last_handled_event : given.a_catching_up_in_flight_state
{
    static readonly Key _partition = "partition-one";

    void Establish() =>
        _storedState = _storedState with
        {
            NextEventSequenceNumber = 7UL,
            LastHandledEventSequenceNumber = 9UL,
            InFlightPartitions = new HashSet<Key> { _partition }
        };

    async Task Because() => await _state.OnEnter(_storedState);

    [Fact] void should_start_catch_up_from_the_earlier_next_position() => _jobsManager
        .Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == 7UL));
}
