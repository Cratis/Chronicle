// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog;

/// <summary>
/// The fork points were asked for before anything was started, so they are answered from what the catalog kept in memory
/// while branches were started and discarded.
/// </summary>
public class when_getting_fork_points : given.a_branch_catalog
{
    static readonly BranchLease _lease = new(TimeSpan.FromHours(10), TimeSpan.FromHours(5));
    IEnumerable<BranchForkPoint> _ofMain;
    IEnumerable<BranchForkPoint> _ofStaging;

    async Task Establish()
    {
        await _catalog.GetForkPoints(BranchOrigin.Main);
        await _catalog.RegisterRehearsal("Staging", false);
        await _catalog.Start("Simulation", "of-main", BranchOrigin.Main, [], _lease);
        await _catalog.Start("Simulation", "of-staging", "Staging", [], _lease);
        await _catalog.Start("Simulation", "discarded", BranchOrigin.Main, [], _lease);
        await _catalog.Discard("Simulation", "discarded");
    }

    async Task Because()
    {
        _ofMain = await _catalog.GetForkPoints(BranchOrigin.Main);
        _ofStaging = await _catalog.GetForkPoints("Staging");
    }

    [Fact] void should_give_main_its_open_branches_and_those_seeing_it_through_the_rehearsal() =>
        _ofMain.ShouldContainOnly([
            new BranchForkPoint(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "of-main"), _tail, false),
            new BranchForkPoint(BranchScope.ForBranch("tenant-a", "Staging", "of-staging"), _tail, true)]);

    [Fact] void should_give_the_rehearsal_its_own_branches() =>
        _ofStaging.ShouldContainOnly([new BranchForkPoint(BranchScope.ForBranch("tenant-a", "Staging", "of-staging"), _tail, false)]);
}
