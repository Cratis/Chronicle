// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_observer_is_at_the_caught_up_boundary : given.an_observer_with_a_persisted_cursor
{
    protected override EventSequenceNumber GrainTail => 100UL;

    [Fact] void should_not_read_the_storage_tail() => _eventSequenceStorage.DidNotReceive().GetTailSequenceNumber();
    [Fact] async Task should_not_enter_quarantine() => (await _observer.IsObserverQuarantined()).ShouldBeFalse();
}
