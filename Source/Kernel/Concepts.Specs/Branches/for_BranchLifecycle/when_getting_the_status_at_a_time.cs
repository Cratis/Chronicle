// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle;

public class when_getting_the_status_at_a_time : given.a_branch
{
    [Fact] void should_be_active_before_the_warning() => BranchLifecycle.StatusAt(_branch, Started.AddHours(7.9)).ShouldEqual(BranchStatus.Active);
    [Fact] void should_be_expiring_during_the_last_fifth_of_the_lease() => BranchLifecycle.StatusAt(_branch, Started.AddHours(8)).ShouldEqual(BranchStatus.Expiring);
    [Fact] void should_be_expired_when_the_lease_ran_out() => BranchLifecycle.StatusAt(_branch, Started.AddHours(10)).ShouldEqual(BranchStatus.Expired);
    [Fact] void should_be_purged_when_the_grace_period_ran_out() => BranchLifecycle.StatusAt(_branch, Started.AddHours(15)).ShouldEqual(BranchStatus.Purged);
    [Fact] void should_keep_a_discarded_branch_discarded() => BranchLifecycle.StatusAt(_branch with { Status = BranchStatus.Discarded }, Started.AddHours(20)).ShouldEqual(BranchStatus.Discarded);
    [Fact] void should_keep_a_rehearsal_active_forever() => BranchLifecycle.StatusAt(BranchDescriptor.ForRehearsal("Staging", false, Started), Started.AddYears(10)).ShouldEqual(BranchStatus.Active);
}
