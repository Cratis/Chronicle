// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.when_main_changes_an_instance;

/// <summary>
/// Main processes an event from before the fork point late, after the branch was started: the event is part of what the
/// branch sees.
/// </summary>
public class up_to_the_fork : given.a_branch_of_main
{
    string? _inBranch;

    async Task Because()
    {
        await ChangeMain("a", "paid", ForkPoint);
        _inBranch = await StatusIn(_branch, "a");
    }

    [Fact] void should_show_the_change_in_the_branch() => _inBranch.ShouldEqual("paid");
    [Fact] void should_not_copy_anything_into_the_branch() => _branchOwn.Collection.ShouldBeEmpty();
}
