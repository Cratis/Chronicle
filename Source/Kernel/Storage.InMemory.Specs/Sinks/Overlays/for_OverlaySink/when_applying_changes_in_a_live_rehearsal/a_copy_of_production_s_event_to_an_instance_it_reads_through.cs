// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

public class a_copy_of_production_s_event_to_an_instance_it_reads_through : given.a_live_rehearsal_over_production
{
    bool _removed;

    async Task Because()
    {
        await Apply("a", ProductionEvent(5UL, 11UL), Set(null, "status", "shipped"));
        _removed = await _tombstones.IsRemoved(KeyFor("a"));
    }

    [Fact] void should_not_copy_the_instance() => Row(_own, "a").ShouldBeNull();
    [Fact] void should_not_record_a_tombstone() => _removed.ShouldBeFalse();
    [Fact] void should_never_write_to_production() => Row(_origin, "a")!["status"].ShouldEqual("placed");
}
