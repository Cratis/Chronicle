// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchForkPoints;

public class when_finding_the_branches_an_event_comes_after : Specification
{
    static readonly BranchForkPoint _atTwenty = new(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "twenty"), 20UL, false);
    static readonly BranchForkPoint _atFive = new(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "five"), 5UL, false);
    static readonly BranchForkPoint _ofAnEmptyOrigin = new(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "empty"), EventSequenceNumber.Unavailable, false);
    BranchForkPoints _forkPoints;

    void Establish() => _forkPoints = new([_atTwenty, _atFive, _ofAnEmptyOrigin]);

    [Fact] void should_keep_them_ordered_by_fork_point() => _forkPoints.All.ShouldContainOnly([_ofAnEmptyOrigin, _atFive, _atTwenty]);
    [Fact] void should_find_only_the_branch_of_an_empty_origin_for_the_first_event() => _forkPoints.ForkedBefore(EventSequenceNumber.First).ShouldContainOnly([_ofAnEmptyOrigin]);
    [Fact] void should_not_find_a_branch_for_its_own_fork_point() => _forkPoints.ForkedBefore(5UL).ShouldContainOnly([_ofAnEmptyOrigin]);
    [Fact] void should_find_the_branches_forked_before_the_event() => _forkPoints.ForkedBefore(6UL).ShouldContainOnly([_ofAnEmptyOrigin, _atFive]);
    [Fact] void should_find_every_branch_for_a_later_event() => _forkPoints.ForkedBefore(21UL).ShouldContainOnly([_ofAnEmptyOrigin, _atFive, _atTwenty]);
    [Fact] void should_find_nothing_for_an_unavailable_event() => _forkPoints.ForkedBefore(EventSequenceNumber.Unavailable).ShouldBeEmpty();
}
