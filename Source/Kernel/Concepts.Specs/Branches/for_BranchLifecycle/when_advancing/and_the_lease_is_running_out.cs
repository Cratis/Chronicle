// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_advancing;

public class and_the_lease_is_running_out : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Advance(_branch, Started.AddHours(9));

    [Fact] void should_be_expiring() => _transition.Branch.Status.ShouldEqual(BranchStatus.Expiring);
    [Fact] void should_report_only_the_warning() => _transition.Entered.ShouldEqualInOrder([BranchStatus.Expiring]);
}
