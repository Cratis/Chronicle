// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.when_main_changes_an_instance;

public class after_the_fork : given.a_branch_of_main
{
    string? _inMain;
    string? _inBranch;

    async Task Because()
    {
        await ChangeMain("a", "shipped", ForkPoint + 1);
        _inMain = await StatusIn(_main, "a");
        _inBranch = await StatusIn(_branch, "a");
    }

    [Fact] void should_change_main() => _inMain.ShouldEqual("shipped");
    [Fact] void should_keep_the_branch_at_the_fork_point() => _inBranch.ShouldEqual("placed");
    [Fact] void should_keep_the_old_version_in_the_branch() => Row(_branchOwn, "a")!["status"].ShouldEqual("placed");
}
