// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_advancing;

public class and_nothing_is_due : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.Advance(_branch, Started.AddHours(1));

    [Fact] void should_report_no_changes() => _transition.HasChanges.ShouldBeFalse();
    [Fact] void should_return_the_branch_unchanged() => _transition.Branch.ShouldEqual(_branch);
}
