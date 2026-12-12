// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_discarding;

public class and_it_is_open : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Discard(_branch, Started.AddHours(1));

    [Fact] void should_be_discarded() => _transition.Branch.Status.ShouldEqual(BranchStatus.Discarded);
    [Fact] void should_report_the_discard() => _transition.Entered.ShouldEqualInOrder([BranchStatus.Discarded]);
}
