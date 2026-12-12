// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_advancing;

public class and_the_grace_period_ran_out_unobserved : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Advance(_branch, Started.AddDays(30));

    [Fact] void should_be_purged() => _transition.Branch.Status.ShouldEqual(BranchStatus.Purged);
    [Fact] void should_report_every_status_it_passed_through_in_order() => _transition.Entered.ShouldEqualInOrder([BranchStatus.Expiring, BranchStatus.Expired, BranchStatus.Purged]);
    [Fact] void should_record_when_it_changed() => _transition.Branch.LastChanged.ShouldEqual(Started.AddDays(30));
}
