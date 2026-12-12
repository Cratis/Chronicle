// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

public class a_copy_of_production_s_event_removing_an_instance_it_reads_through : given.a_live_rehearsal_over_production
{
    bool _removed;

    async Task Because()
    {
        await Apply("b", ProductionEvent(5UL, 11UL), new Removed(new ExpandoObject()));
        _removed = await _tombstones.IsRemoved(KeyFor("b"));
    }

    [Fact] void should_not_record_a_tombstone() => _removed.ShouldBeFalse();
    [Fact] void should_not_create_an_instance() => Row(_own, "b").ShouldBeNull();
}
