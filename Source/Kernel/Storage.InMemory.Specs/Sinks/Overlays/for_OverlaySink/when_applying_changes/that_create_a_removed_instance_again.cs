// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class that_create_a_removed_instance_again : given.an_overlay_over_an_origin
{
    bool _tombstoned;

    async Task Establish()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, new Removed(initial!)), WrittenAt);
    }

    async Task Because()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "recreated")), WrittenAt + 1);
        _tombstoned = await _tombstones.IsRemoved(KeyFor("a"));
    }

    [Fact] void should_forget_the_tombstone() => _tombstoned.ShouldBeFalse();
    [Fact] void should_create_the_instance_in_the_rehearsal() => Row(_own, "a")!["status"].ShouldEqual("recreated");
    [Fact] void should_not_bring_back_what_the_origin_has() => Row(_own, "a")!.ContainsKey("customerName").ShouldBeFalse();
}
