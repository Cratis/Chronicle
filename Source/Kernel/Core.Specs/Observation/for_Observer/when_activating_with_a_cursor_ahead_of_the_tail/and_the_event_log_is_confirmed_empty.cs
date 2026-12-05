// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_event_log_is_confirmed_empty : given.an_observer_with_a_persisted_cursor
{
    protected override EventSequenceNumber GrainTail => EventSequenceNumber.Unavailable;
    protected override EventSequenceNumber StorageTail => EventSequenceNumber.Unavailable;

    [Fact] async Task should_enter_quarantine() => (await _observer.GetCurrentState()).ShouldBeOfExactType<QuarantinedObserver>();
    [Fact] void should_keep_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
}
