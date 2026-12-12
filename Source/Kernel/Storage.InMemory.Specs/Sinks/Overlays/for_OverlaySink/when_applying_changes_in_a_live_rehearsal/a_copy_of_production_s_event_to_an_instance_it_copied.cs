// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal holds an order back after it saw everything production had (watermark 10, production's last change).
/// Production then renames the customer (11).
/// </summary>
public class a_copy_of_production_s_event_to_an_instance_it_copied : given.a_live_rehearsal_over_production
{
    EventSequenceNumber? _splicePoint;

    async Task Because()
    {
        await Apply("a", RehearsalEvent(4UL, SeededAt), Set(null, "status", "held"));
        await Apply("a", ProductionEvent(5UL, 11UL), Set(null, "customerName", "renamed"));
        _splicePoint = await _overlay.SplicePointOf(KeyFor("a"));
    }

    [Fact] void should_apply_production_s_change_on_top_of_the_rehearsal_s() => Row(_own, "a")!["customerName"].ShouldEqual("renamed");
    [Fact] void should_keep_the_rehearsal_s_change() => Row(_own, "a")!["status"].ShouldEqual("held");
    [Fact] void should_splice_at_the_watermark_when_the_copy_holds_nothing_after_it() => _splicePoint.ShouldEqual(new EventSequenceNumber(SeededAt));
    [Fact] void should_never_write_to_production() => Row(_origin, "a")!["customerName"].ShouldEqual("first customer");
}
