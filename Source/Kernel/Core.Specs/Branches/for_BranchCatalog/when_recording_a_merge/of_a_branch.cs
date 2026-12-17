// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class of_a_branch : given.a_branch_catalog
{
    BranchDescriptor _merged;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
    }

    async Task Because() => _merged = await _catalog.RecordMerge(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1"), 3);

    [Fact] async Task should_mark_storage_removal_pending() => (await _storage.Get(_merged.Name, _merged.Id))!.StorageRemovalPending.ShouldBeTrue();
    [Fact] void should_end_the_branch() => _merged.Status.ShouldEqual(BranchStatus.Merged);
    [Fact] void should_record_the_merge() => _appended.ShouldContainOnly(new BranchMerged("Simulation", "run-1", BranchKind.Branch, 3));
    [Fact] async Task should_no_longer_hold_it_as_open() => (await _catalog.Find(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1"))).ShouldBeNull();
}
