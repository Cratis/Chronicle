// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class to_an_instance_only_the_origin_has : given.an_overlay_over_an_origin
{
    async Task Because()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "shipped")), WrittenAt);
    }

    [Fact] void should_write_the_change_to_the_rehearsal() => Row(_own, "a")!["status"].ShouldEqual("shipped");
    [Fact] void should_keep_the_rest_of_the_instance() => Row(_own, "a")!["customerName"].ShouldEqual("first customer");
    [Fact] void should_never_write_to_the_origin() => Row(_origin, "a")!["status"].ShouldEqual("placed");
    [Fact] void should_only_copy_the_instance_written_to() => Row(_own, "b").ShouldBeNull();
}
