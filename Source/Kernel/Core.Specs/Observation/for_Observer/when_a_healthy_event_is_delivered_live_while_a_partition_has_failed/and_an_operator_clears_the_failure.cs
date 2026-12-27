// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// An operator clears the failure without a retry, so nothing reads the held-back event 2 any longer.
/// </summary>
public class and_an_operator_clears_the_failure : given.a_held_back_event_above_the_failed_position
{
    async Task Because() => await _observer.ClearFailedPartitions();

    [Fact] void should_catch_the_partition_up_from_the_held_back_event() => _partitionCatchUps.ShouldEqual([2UL]);
    [Fact] void should_hold_the_cursor_at_the_held_back_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
}
