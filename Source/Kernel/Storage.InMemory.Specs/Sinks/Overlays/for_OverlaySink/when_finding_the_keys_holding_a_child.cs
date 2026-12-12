// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_finding_the_keys_holding_a_child : given.an_overlay_over_an_origin
{
    IReadOnlyCollection<Key> _keys;

    async Task Establish()
    {
        var a = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(a, Set(a, "status", "shipped")), WrittenAt);
        var b = await ReadForWrite("b");
        await _overlay.ApplyChanges(KeyFor("b"), Changeset(b, new Removed(b!)), WrittenAt + 1);
    }

    async Task Because() => _keys = await _overlay.FindKeysHoldingChild(new ChildRemovedFromAll(new PropertyPath("lines"), new PropertyPath("lineId"), "line-1", ArrayIndexers.NoIndexers));

    [Fact] void should_hold_the_rehearsal_instance_once_and_leave_out_the_removed_one() => _keys.Select(key => key.Value).ShouldContainOnly("a");
}
