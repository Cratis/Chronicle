// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.when_main_changes_an_instance;

public class the_branch_changed_already : given.a_branch_of_main
{
    string? _inBranch;

    async Task Establish()
    {
        var initial = await _branch.FindOrDefault(KeyFor("a"));
        await _branch.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "returned")), ForkPoint + 1);
    }

    async Task Because()
    {
        await ChangeMain("a", "shipped", ForkPoint + 1);
        _inBranch = await StatusIn(_branch, "a");
    }

    [Fact] void should_keep_the_branch_s_own_version() => _inBranch.ShouldEqual("returned");
}
