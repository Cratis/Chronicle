// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class that_remove_a_child_from_all : given.an_overlay_over_an_origin
{
    async Task Because()
    {
        // The product line was discontinued in the rehearsal: every order holding it loses it.
        var initial = await ReadForWrite("a");
        var removal = new ChildRemovedFromAll(new PropertyPath("lines"), new PropertyPath("lineId"), "line-1", ArrayIndexers.NoIndexers);
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, removal), WrittenAt);
    }

    [Fact] void should_remove_the_child_from_the_instance_written_to() => Lines(Row(_own, "a")!).ShouldBeEmpty();
    [Fact] void should_copy_and_remove_the_child_from_every_other_instance_holding_it() => Lines(Row(_own, "b")!).ShouldBeEmpty();
    [Fact] void should_keep_the_rest_of_the_other_instance() => Row(_own, "b")!["customerName"].ShouldEqual("second customer");
    [Fact] void should_never_write_to_the_origin() => Lines(Row(_origin, "b")!).Length.ShouldEqual(1);
}
