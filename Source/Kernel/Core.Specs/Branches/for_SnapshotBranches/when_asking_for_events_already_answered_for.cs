// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_SnapshotBranches;

public class when_asking_for_events_already_answered_for : given.snapshot_branches
{
    IReadOnlyList<BranchForkPoint> _forLaterEvent;
    IReadOnlyList<BranchForkPoint> _forEarlierEvent;

    async Task Because()
    {
        _forLaterEvent = await _snapshots.ForkedBefore("shop", "tenant-a", ForkPoint + 5);
        _forEarlierEvent = await _snapshots.ForkedBefore("shop", "tenant-a", ForkPoint);
    }

    [Fact] void should_find_the_branch_the_later_event_comes_after() => _forLaterEvent.ShouldContainOnly([_branch]);
    [Fact] void should_not_find_the_branch_for_its_fork_point() => _forEarlierEvent.ShouldBeEmpty();
    [Fact] void should_ask_the_catalog_once() => _catalog.Received(1).GetForkPoints(BranchOrigin.Main);
}
