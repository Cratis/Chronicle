// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_the_grain_reading_is_behind_but_storage_is_not : given.an_observer_with_a_persisted_cursor
{
    protected override EventSequenceNumber StorageTail => 100UL;

    [Fact] async Task should_not_enter_quarantine() => (await _observer.IsObserverQuarantined()).ShouldBeFalse();
}
