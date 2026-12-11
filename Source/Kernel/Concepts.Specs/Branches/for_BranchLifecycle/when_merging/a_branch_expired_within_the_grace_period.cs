// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_merging;

public class a_branch_expired_within_the_grace_period : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Merge(_branch, Started + TimeSpan.FromHours(12));

    [Fact] void should_merge_it() => _transition.Branch.Status.ShouldEqual(BranchStatus.Merged);
    [Fact] void should_record_every_status_it_passed_through() => _transition.Entered.ShouldContainOnly(BranchStatus.Expiring, BranchStatus.Expired, BranchStatus.Merged);
}
