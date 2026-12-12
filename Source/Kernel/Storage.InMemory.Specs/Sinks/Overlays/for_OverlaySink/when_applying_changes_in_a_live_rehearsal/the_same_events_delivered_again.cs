// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal's event log, as an observer reads it live: production counts an order (9), the rehearsal holds it back
/// (watermark 10, production's last change), production counts it again (11). Then the observer reads the log again from
/// the start, as recovery or catch-up does, and gets the same result: the order the events apply in is stored with them.
/// </summary>
public class the_same_events_delivered_again : given.a_live_rehearsal_over_production
{
    AppendedEvent[] _log;
    object? _liveCount;
    object? _liveStatus;

    async Task Because()
    {
        _log = [ProductionEvent(3UL, 9UL), RehearsalEvent(4UL, SeededAt), ProductionEvent(5UL, 11UL)];
        await Deliver();
        _liveCount = Row(_own, "a")!["count"];
        _liveStatus = Row(_own, "a")!["status"];
        await Deliver();
    }

    [Fact] void should_apply_production_s_event_after_the_splice_point_once() => _liveCount.ShouldEqual(1);
    [Fact] void should_keep_the_rehearsal_s_change() => _liveStatus.ShouldEqual("held");
    [Fact] void should_reach_the_same_count_when_delivered_again() => Row(_own, "a")!["count"].ShouldEqual(_liveCount);
    [Fact] void should_reach_the_same_status_when_delivered_again() => Row(_own, "a")!["status"].ShouldEqual(_liveStatus);

    async Task Deliver()
    {
        foreach (var @event in _log)
        {
            var initial = await ReadForWrite("a");
            var count = initial is not null && ((IDictionary<string, object?>)initial).TryGetValue("count", out var value) && value is int current ? current : 0;
            var change = BranchProvenance.IsMirrored(@event.Context.Causation) ? Set(initial, "count", count + 1) : Set(initial, "status", "held");
            await _overlay.ApplyChanges(KeyFor("a"), ChangesetFor(@event, initial, change), @event.Context.SequenceNumber, SinkWriteMode.OnlyWhenAdvancingWatermark);
        }
    }
}
