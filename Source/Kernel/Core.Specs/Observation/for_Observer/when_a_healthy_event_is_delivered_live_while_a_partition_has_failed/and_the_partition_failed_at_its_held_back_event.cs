// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The partition fails at the event that was held back, so its retry starts exactly there.
/// </summary>
public class and_the_partition_failed_at_its_held_back_event : given.a_held_back_event_above_the_failed_position
{
    protected override EventSequenceNumber FailedAt => 2UL;

    [Fact] void should_deliver_the_healthy_event_once() => _delivered.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_healthy_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
}
