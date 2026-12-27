// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// Event 1 of the partition is held back before the partition fails at event 2, so its retry does not read the held-back event.
/// </summary>
public class and_the_failed_partition_retries_from_after_its_held_back_event : given.a_healthy_event_delivered_live_after_the_first_lap
{
    protected override bool HeldBackFloorIsReached => true;

    protected override EventSequenceNumber FailedAt => 2UL;

    protected override Task BeforePartitionFails() => HandleLive("failed", 1UL);

    protected override Task OfferLive() => Task.CompletedTask;

    async Task Because()
    {
        _live = true;
        _log.Add((3, "healthy"));
        await HandleLive("healthy", 3UL);
    }

    [Fact] void should_deliver_the_healthy_event() => _delivered.ShouldEqual([3UL]);
    [Fact] void should_keep_the_cursor_at_the_held_back_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
}
