// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_branch : given.a_branch_catalog
{
    BranchDescriptor _branch;
    IEnumerable<BranchDescriptor> _open;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
    }

    async Task Because()
    {
        _branch = await _catalog.Discard("Simulation", "run-1");
        _open = await _catalog.GetOpen("Simulation");
    }

    [Fact] async Task should_mark_storage_removal_pending() => (await _storage.Get(_branch.Name, _branch.Id))!.StorageRemovalPending.ShouldBeTrue();
    [Fact] void should_be_discarded() => _branch.Status.ShouldEqual(BranchStatus.Discarded);
    [Fact] void should_record_it() => _appended.ShouldContainOnly(new BranchDiscarded("Simulation", "run-1"));
    [Fact] void should_no_longer_be_open() => _open.ShouldBeEmpty();
    [Fact] void should_start_deleting_what_it_stored() => _storageCleanup.Received(1).StartRemoving(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1"));
}
