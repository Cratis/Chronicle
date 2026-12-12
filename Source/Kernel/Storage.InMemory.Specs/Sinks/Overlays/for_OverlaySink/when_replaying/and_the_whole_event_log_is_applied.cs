// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_replaying;

public class and_the_whole_event_log_is_applied : given.a_replay_of_a_live_rehearsal
{
    ExpandoObject? _readThroughDuringTheReplay;
    bool _appliedFromBeforeTheRehearsal;

    async Task Because()
    {
        await _overlay.BeginReplay(_context);
        _readThroughDuringTheReplay = await _overlay.FindOrDefault(KeyFor("b"));
        _appliedFromBeforeTheRehearsal = await _overlay.Applies(KeyFor("b"), ProductionEvent(1UL, 1UL));

        // Production's events before the rehearsal, then its own event, then the copy of production's later event.
        await Rebuild(_overlay, "a", ProductionEvent(1UL, 1UL), Set(null, "status", "placed"));
        await Rebuild(_overlay, "b", ProductionEvent(2UL, 2UL), Set(null, "status", "placed"));
        await Rebuild(_overlay, "a", RehearsalEvent(3UL, 2UL), Set(null, "status", "rehearsed"));
        await Rebuild(_overlay, "b", ProductionEvent(4UL, 3UL), new Removed(new ExpandoObject()));
        await _overlay.EndReplay(_context);
    }

    [Fact] void should_not_read_production_s_instances_through() => _readThroughDuringTheReplay.ShouldBeNull();
    [Fact] void should_apply_production_s_events_from_before_the_rehearsal() => _appliedFromBeforeTheRehearsal.ShouldBeTrue();
    [Fact] void should_rebuild_the_instance_the_rehearsal_changed() => Row(_own, "a")!["status"].ShouldEqual("rehearsed");
    [Fact] void should_not_keep_the_instance_production_removed() => Row(_own, "b").ShouldBeNull();
    [Fact] void should_hide_production_s_version_of_the_removed_instance() => _overlay.FindOrDefault(KeyFor("b")).GetAwaiter().GetResult().ShouldBeNull();
    [Fact] void should_record_the_removal_the_replay_made() => _tombstones.IsRemoved(KeyFor("b")).GetAwaiter().GetResult().ShouldBeTrue();
    [Fact] void should_keep_the_removal_the_rehearsal_made_before() => _tombstones.IsRemoved(KeyFor("c")).GetAwaiter().GetResult().ShouldBeTrue();
    [Fact] void should_leave_production_untouched() => Row(_origin, "b")!["status"].ShouldEqual("placed");
    [Fact] void should_no_longer_be_replaying() => _overlay.IsReplaying.ShouldBeFalse();
}
