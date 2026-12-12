// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_ensuring_writable;

public class a_branch_used_after_a_tenth_of_its_lease : given.a_branch_catalog
{
    BranchDescriptor _branch;

    async Task Establish()
    {
        await StartSimulation();
        _appended.Clear();
        _clock.Now = _started + TimeSpan.FromHours(2);
    }

    async Task Because() => _branch = await _catalog.EnsureWritable(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1"));

    [Fact] void should_renew_the_lease_from_now() => _branch.LeaseExpires.ShouldEqual(_clock.Now + TimeSpan.FromHours(10));
    [Fact] void should_record_the_renewal() => _appended.ShouldContainOnly(new BranchRenewed("Simulation", "run-1", _clock.Now + TimeSpan.FromHours(10)));
    [Fact] async Task should_save_the_renewal() => (await _storage.Get("Simulation", "run-1"))!.LeaseExpires.ShouldEqual(_branch.LeaseExpires);
}
