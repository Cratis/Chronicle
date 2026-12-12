// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.when_main_changes_an_instance_a_branch_sees_through_a_rehearsal;

public class and_the_rehearsal_has_not_changed_it : given.a_branch_of_a_rehearsal
{
    string? _inRehearsal;
    string? _inBranch;

    async Task Because()
    {
        await ChangeMain("a", "shipped", ForkPoint + 1);
        _inRehearsal = await StatusIn(_rehearsal, "a");
        _inBranch = await StatusIn(_branchOfRehearsal, "a");
    }

    [Fact] void should_show_the_change_in_the_rehearsal_which_sees_main_live() => _inRehearsal.ShouldEqual("shipped");
    [Fact] void should_keep_the_branch_at_its_fork_point() => _inBranch.ShouldEqual("placed");
}
