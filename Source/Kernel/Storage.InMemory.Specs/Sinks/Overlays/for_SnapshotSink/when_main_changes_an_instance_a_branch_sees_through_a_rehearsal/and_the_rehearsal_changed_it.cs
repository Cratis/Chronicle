// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.when_main_changes_an_instance_a_branch_sees_through_a_rehearsal;

public class and_the_rehearsal_changed_it : given.a_branch_of_a_rehearsal
{
    string? _inBranch;

    async Task Establish()
    {
        var initial = await _rehearsal.FindOrDefault(KeyFor("a"));
        await _rehearsal.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "rehearsed")), 1UL);
    }

    async Task Because()
    {
        await ChangeMain("a", "shipped", ForkPoint + 1);
        _inBranch = await StatusIn(_branchOfRehearsal, "a");
    }

    [Fact] void should_leave_the_branch_reading_the_rehearsal_s_version() => _inBranch.ShouldEqual("rehearsed");
    [Fact] void should_not_copy_main_s_version_into_the_branch() => _branchOfRehearsalOwn.Collection.ShouldBeEmpty();
}
