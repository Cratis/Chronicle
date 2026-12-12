// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchDescriptor;

public class when_creating_a_branch : Specification
{
    static readonly DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact] void should_refuse_a_branch_without_a_lease() => Catch.Exception(() => Create(null)).ShouldBeOfExactType<BranchLeaseRequired>();
    [Fact] void should_refuse_a_lease_without_a_duration() => Catch.Exception(() => Create(new(TimeSpan.Zero, TimeSpan.FromDays(1)))).ShouldBeOfExactType<InvalidBranchLease>();
    [Fact] void should_refuse_a_lease_without_a_grace_period() => Catch.Exception(() => Create(new(TimeSpan.FromDays(1), TimeSpan.Zero))).ShouldBeOfExactType<InvalidBranchLease>();
    [Fact] void should_accept_a_lease_of_any_length() => Create(new(TimeSpan.FromDays(3650), TimeSpan.FromDays(3650))).Status.ShouldEqual(BranchStatus.Active);
    [Fact] void should_expire_the_lease_a_duration_after_it_started() => Create(new(TimeSpan.FromHours(10), TimeSpan.FromHours(1))).LeaseExpires.ShouldEqual(_now.AddHours(10));
    [Fact] void should_derive_the_suffix_from_the_identifier() => Create(new(TimeSpan.FromHours(10), TimeSpan.FromHours(1))).Suffix.ShouldEqual(BranchSuffix.For(new BranchId("run-1")));
    [Fact] void should_keep_the_fork_point() => Create(new(TimeSpan.FromHours(10), TimeSpan.FromHours(1))).ForkPoint.ShouldEqual(new EventSequenceNumber(41));
    [Fact] void should_see_main_from_its_fork_point() => Create(new(TimeSpan.FromHours(10), TimeSpan.FromHours(1))).MainForkPoint.ShouldEqual(new EventSequenceNumber(41));
    [Fact] void should_see_main_through_a_rehearsal_from_main_s_tail_when_it_started() =>
        BranchDescriptor.ForBranch("Simulation", "run-1", "Staging", 3UL, [], new(TimeSpan.FromHours(10), TimeSpan.FromHours(1)), _now, 41UL).MainForkPoint.ShouldEqual(new EventSequenceNumber(41));
    [Fact] void should_combine_the_rehearsal_s_suffix_and_its_own_for_a_branch_of_a_rehearsal() =>
        BranchDescriptor.ForBranch("Simulation", "run-1", "Staging", 3UL, [], new(TimeSpan.FromHours(10), TimeSpan.FromHours(1)), _now, 41UL).Suffix
            .ShouldEqual(new BranchSuffix($"staging~{BranchSuffix.For(new BranchId("run-1")).Value}"));
    [Fact] void should_be_a_branch() => Create(new(TimeSpan.FromHours(10), TimeSpan.FromHours(1))).Kind.ShouldEqual(BranchKind.Branch);

    static BranchDescriptor Create(BranchLease? lease) =>
        BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, 41UL, ["what-if"], lease, _now);
}
