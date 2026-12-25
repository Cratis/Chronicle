// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// A silo of an earlier release is in the cluster, so what is held back is only kept in memory and the cursor is its only durable trace.
/// </summary>
public class and_held_back_events_can_not_be_persisted : given.a_healthy_event_delivered_live_after_the_first_lap
{
    ulong[] _deliveredDuringFirstLap;
    ulong _cursorDuringFirstLap;

    protected override Task BeforePartitionFails() => HandleLive("failed", 2UL);

    protected override Task OfferLive() => Task.CompletedTask;

    async Task Because()
    {
        _live = true;
        _log.Add((3, "healthy"));
        await HandleLive("healthy", 3UL);
        _deliveredDuringFirstLap = [.. _delivered];
        _cursorDuringFirstLap = _stateStorage.State.NextEventSequenceNumber;
    }

    [Fact] void should_deliver_it_live() => _deliveredDuringFirstLap.ShouldEqual([3UL]);
    [Fact] void should_keep_the_cursor_at_the_held_back_event() => _cursorDuringFirstLap.ShouldEqual(2UL);
}
