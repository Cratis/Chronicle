// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_operator_clears_the_quarantine : given.an_observer_with_a_persisted_cursor
{
    async Task Because() => await _observer.ClearObserverQuarantine();

    [Fact] void should_move_the_cursor_to_the_position_after_the_confirmed_tail() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)81UL);
    [Fact] async Task should_leave_quarantine() => (await _observer.IsObserverQuarantined()).ShouldBeFalse();
    [Fact] void should_clear_the_quarantine_reason() => _stateStorage.State.QuarantineReason.ShouldEqual(ObserverQuarantineReason.None);
}
