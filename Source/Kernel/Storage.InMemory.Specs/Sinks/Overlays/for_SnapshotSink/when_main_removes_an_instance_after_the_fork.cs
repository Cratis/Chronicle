// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink;

public class when_main_removes_an_instance_after_the_fork : given.a_branch_of_main
{
    string? _inBranch;

    async Task Because()
    {
        var initial = await _main.FindOrDefault(KeyFor("a"));
        await _snapshot.ApplyChanges(KeyFor("a"), Changeset(initial, new Removed(initial!)), ForkPoint + 1);
        _inBranch = await StatusIn(_branch, "a");
    }

    [Fact] void should_remove_it_from_main() => Row(_main, "a").ShouldBeNull();
    [Fact] void should_keep_it_in_the_branch() => _inBranch.ShouldEqual("placed");
}
