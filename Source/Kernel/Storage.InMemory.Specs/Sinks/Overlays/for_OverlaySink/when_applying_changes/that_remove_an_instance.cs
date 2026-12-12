// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class that_remove_an_instance : given.an_overlay_over_an_origin
{
    bool _tombstoned;

    async Task Because()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, new Removed(initial!)), WrittenAt);
        _tombstoned = await _tombstones.IsRemoved(KeyFor("a"));
    }

    [Fact] void should_write_a_tombstone() => _tombstoned.ShouldBeTrue();
    [Fact] void should_not_copy_the_instance() => Row(_own, "a").ShouldBeNull();
    [Fact] void should_never_remove_it_from_the_origin() => Row(_origin, "a").ShouldNotBeNull();
}
