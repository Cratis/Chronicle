// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed.given;

/// <summary>
/// The queue skipped event 2 of the failed partition when live delivery started and spilled the observer to catch-up. The round has
/// nothing to read. It is the second in a row, so the observer settles in observing and routes again after a short delay.
/// </summary>
public class a_live_start_gap_spilled_to_catch_up : a_healthy_event_delivered_live_after_the_first_lap
{
    protected int _startedBySpill;
    protected EventSequenceNumber _cursorAfterSpill;
    int _concluded;

    protected override Task OfferLive() => Task.CompletedTask;

    async Task Establish()
    {
        // Keeps event 3 out of the log until the spill has been handled.
        _live = true;
        _log.RemoveAt(2);
        await ConcludeFirstLap();
        _log.Add((2, "failed"));
        var before = _started.Count;
        await _observer.CatchUp();
        _startedBySpill = _started.Count - before;
        if (_startedBySpill > 0) await _observer.CaughtUp(_started[^1].Job, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
        _cursorAfterSpill = _stateStorage.State.NextEventSequenceNumber;
        _concluded = _started.Count;
    }

    protected Task RouteAgain() => _silo.TimerRegistry.FireAllAsync();

    protected Task DeliverHealthyEventLive()
    {
        _log.Add((3, "healthy"));
        return HandleLive("healthy", 3UL);
    }

    protected Task RunCatchUpsStartedSinceTheSpill() => RunStartedCatchUps(_concluded);
}
