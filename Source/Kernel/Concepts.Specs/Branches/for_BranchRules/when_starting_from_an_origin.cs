// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchRules;

public class when_starting_from_an_origin : Specification
{
    static readonly BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);
    static readonly BranchDescriptor _branch = BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, 1UL, [], new(TimeSpan.FromDays(1), TimeSpan.FromDays(1)), DateTimeOffset.UnixEpoch);

    [Fact] void should_allow_main() => Catch.Exception(() => BranchRules.EnsureCanStartFrom(BranchOrigin.Main, [])).ShouldBeNull();
    [Fact] void should_allow_a_registered_rehearsal() => Catch.Exception(() => BranchRules.EnsureCanStartFrom("staging", [_rehearsal])).ShouldBeNull();
    [Fact] void should_refuse_a_branch() => Catch.Exception(() => BranchRules.EnsureCanStartFrom("Simulation", [_branch])).ShouldBeOfExactType<BranchOnBranchNotAllowed>();
    [Fact] void should_refuse_an_unknown_origin() => Catch.Exception(() => BranchRules.EnsureCanStartFrom("Preview", [])).ShouldBeOfExactType<UnknownBranchOrigin>();
    [Fact] void should_refuse_a_merged_rehearsal() => Catch.Exception(() => BranchRules.EnsureCanStartFrom("Staging", [_rehearsal with { Status = BranchStatus.Merged }])).ShouldBeOfExactType<UnknownBranchOrigin>();
}
