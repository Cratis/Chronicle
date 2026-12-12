// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal holds an order back with watermark 7, but by the time its observer copies the order production's
/// observer is ahead and the order already holds production's change 10. The copy of production's event 9 comes after
/// the rehearsal's event in the rehearsal's log, and so does 12.
/// </summary>
public class a_copy_of_production_s_event_the_copy_already_holds : given.a_live_rehearsal_over_production
{
    EventSequenceNumber? _splicePoint;

    async Task Because()
    {
        await Apply("a", RehearsalEvent(4UL, 7UL), Set(null, "status", "held"));
        await Apply("a", ProductionEvent(5UL, 9UL), Set(null, "status", "shipped"));
        await Apply("a", ProductionEvent(6UL, 12UL), Set(null, "customerName", "renamed"));
        _splicePoint = await _overlay.SplicePointOf(KeyFor("a"));
    }

    [Fact] void should_record_the_last_production_event_the_copy_holds() => _splicePoint.ShouldEqual(new EventSequenceNumber(SeededAt));
    [Fact] void should_not_apply_an_event_the_copy_already_holds_again() => Row(_own, "a")!["status"].ShouldEqual("held");
    [Fact] void should_apply_production_s_events_after_the_splice_point() => Row(_own, "a")!["customerName"].ShouldEqual("renamed");
}
