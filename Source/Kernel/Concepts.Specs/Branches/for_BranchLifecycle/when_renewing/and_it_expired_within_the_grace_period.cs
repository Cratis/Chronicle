// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing;

public class and_it_expired_within_the_grace_period : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Renew(_branch, Started.AddHours(12));

    [Fact] void should_be_active_again() => _transition.Branch.Status.ShouldEqual(BranchStatus.Active);
    [Fact] void should_extend_the_lease_a_full_duration_from_now() => _transition.Branch.LeaseExpires.ShouldEqual(Started.AddHours(22));
    [Fact] void should_report_the_expiry_before_the_renewal() => _transition.Entered.ShouldEqualInOrder([BranchStatus.Expiring, BranchStatus.Expired, BranchStatus.Active]);
}
