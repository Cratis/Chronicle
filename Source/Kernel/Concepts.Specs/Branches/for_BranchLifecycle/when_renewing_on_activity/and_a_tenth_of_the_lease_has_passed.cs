// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing_on_activity;

public class and_a_tenth_of_the_lease_has_passed : given.a_branch
{
    static readonly DateTimeOffset _now = Started + TimeSpan.FromHours(1);
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.RenewOnActivity(_branch, _now);

    [Fact] void should_extend_the_lease_from_now() => _transition.Branch.LeaseExpires.ShouldEqual(_now + TimeSpan.FromHours(10));
    [Fact] void should_record_the_renewal() => _transition.Entered.ShouldContainOnly(BranchStatus.Active);
}
