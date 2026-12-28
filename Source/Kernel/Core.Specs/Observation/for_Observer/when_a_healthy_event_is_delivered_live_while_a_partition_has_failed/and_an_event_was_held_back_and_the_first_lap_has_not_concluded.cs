// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// Event 2 of the partition is held back before the partition fails at event 0, and event 3 is delivered live before the first
/// lap concludes, so the shared cursor is still at 0 when the held-back event limits it.
/// </summary>
public class and_an_event_was_held_back_and_the_first_lap_has_not_concluded : given.a_healthy_event_delivered_live_after_the_first_lap
{
    ulong[] _deliveredDuringFirstLap;
    ulong _cursorDuringFirstLap;

    protected override bool HeldBackFloorIsReached => true;

    protected override Task BeforePartitionFails() => HandleLive("failed", 2UL);

    protected override Task OfferLive() => Task.CompletedTask;

    async Task Because()
    {
        _live = true;
        _log.Add((3, "healthy"));
        await HandleLive("healthy", 3UL);
        _deliveredDuringFirstLap = [.. _delivered];
        _cursorDuringFirstLap = _stateStorage.State.NextEventSequenceNumber;
        await ConcludeFirstLap();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_it_live() => _deliveredDuringFirstLap.ShouldEqual([3UL]);
    [Fact] void should_leave_the_held_back_event_to_the_retry() => _cursorDuringFirstLap.ShouldEqual(4UL);
    [Fact] void should_deliver_it_once() => _delivered.ShouldEqual([3UL]);
}
