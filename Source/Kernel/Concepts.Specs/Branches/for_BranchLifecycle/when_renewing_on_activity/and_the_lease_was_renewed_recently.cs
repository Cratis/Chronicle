// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing_on_activity;

public class and_the_lease_was_renewed_recently : given.a_branch
{
    BranchTransition _transition;

    void Because() => _transition = BranchLifecycle.RenewOnActivity(_branch, Started + TimeSpan.FromMinutes(30));

    [Fact] void should_not_change_the_branch() => _transition.HasChanges.ShouldBeFalse();
    [Fact] void should_keep_the_lease() => _transition.Branch.LeaseExpires.ShouldEqual(_branch.LeaseExpires);
}
