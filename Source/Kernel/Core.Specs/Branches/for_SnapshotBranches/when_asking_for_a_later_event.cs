// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_SnapshotBranches;

/// <summary>
/// A branch started after the catalog last answered has a fork point at or after the events it answered for, but may have
/// forked before a later event, so a later event asks again.
/// </summary>
public class when_asking_for_a_later_event : given.snapshot_branches
{
    static readonly BranchForkPoint _startedLater = new(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "later"), ForkPoint + 1, false);
    IReadOnlyList<BranchForkPoint> _forkedBefore;

    async Task Establish()
    {
        await _snapshots.ForkedBefore("shop", "tenant-a", ForkPoint + 1);
        _catalog.GetForkPoints(BranchOrigin.Main).Returns([_branch, _startedLater]);
    }

    async Task Because() => _forkedBefore = await _snapshots.ForkedBefore("shop", "tenant-a", ForkPoint + 2);

    [Fact] void should_find_the_branch_started_since() => _forkedBefore.ShouldContainOnly([_branch, _startedLater]);
    [Fact] void should_ask_the_catalog_again() => _catalog.Received(2).GetForkPoints(BranchOrigin.Main);
}
