// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_finding_a_root_by_child_value : given.an_overlay_over_an_origin
{
    Option<Key> _inTheOrigin;
    Option<Key> _changedInTheRehearsal;
    Option<Key> _removedInTheRehearsal;
    Option<Key> _withinARemovedRoot;

    async Task Establish()
    {
        var a = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(a, Set(a, "customerId", "third")), WrittenAt);
        var b = await ReadForWrite("b");
        await _overlay.ApplyChanges(KeyFor("b"), Changeset(b, new Removed(b!)), WrittenAt + 1);
    }

    async Task Because()
    {
        _inTheOrigin = await _overlay.TryFindRootKeyByChildValue(new PropertyPath("lines.lineId"), "line-1");
        _changedInTheRehearsal = await _overlay.TryFindRootKeyByChildValue(new PropertyPath("customerId"), "third");
        _removedInTheRehearsal = await _overlay.TryFindRootKeyByChildValue(new PropertyPath("customerId"), "second");
        _withinARemovedRoot = await _overlay.TryFindRootKeyByChildValueInRoot(new PropertyPath("lines.lineId"), "line-1", KeyFor("b"));
    }

    [Fact] void should_find_the_rehearsal_instance_before_the_origin() => ValueOf(_inTheOrigin).ShouldEqual("a");
    [Fact] void should_find_a_value_the_rehearsal_changed() => ValueOf(_changedInTheRehearsal).ShouldEqual("a");
    [Fact] void should_not_find_an_instance_the_rehearsal_removed() => ValueOf(_removedInTheRehearsal).ShouldBeNull();
    [Fact] void should_not_look_inside_a_root_the_rehearsal_removed() => ValueOf(_withinARemovedRoot).ShouldBeNull();

    static object? ValueOf(Option<Key> result) => result.TryGetValue(out var key) ? key.Value : null;
}
