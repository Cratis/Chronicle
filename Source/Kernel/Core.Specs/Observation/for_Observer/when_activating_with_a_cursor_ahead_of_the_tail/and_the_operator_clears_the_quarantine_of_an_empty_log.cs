// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_operator_clears_the_quarantine_of_an_empty_log : given.an_observer_with_a_persisted_cursor
{
    protected override EventSequenceNumber GrainTail => EventSequenceNumber.Unavailable;
    protected override EventSequenceNumber StorageTail => EventSequenceNumber.Unavailable;

    async Task Because() => await _observer.ClearObserverQuarantine();

    [Fact] void should_move_the_cursor_to_the_first_position() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(EventSequenceNumber.First);
}
