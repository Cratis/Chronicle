// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchScope;

public class when_addressing : Specification
{
    static readonly BranchSuffix _run = BranchSuffix.For(new BranchId("run-1"));

    [Fact] void should_address_a_rehearsal_by_its_lowercased_name() => BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace.Value.ShouldEqual("tenant-a~staging");
    [Fact] void should_address_a_branch_of_main_through_main() => BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").ScopedNamespace.Value.ShouldEqual($"tenant-a~main~{_run}");
    [Fact] void should_address_a_branch_of_a_rehearsal_through_the_rehearsal() => BranchScope.ForBranch("tenant-a", "Staging", "run-1").ScopedNamespace.Value.ShouldEqual($"tenant-a~staging~{_run}");
    [Fact] void should_read_a_rehearsal_through_main() => BranchScope.ForRehearsal("tenant-a", "Staging").OriginNamespace.Value.ShouldEqual("tenant-a");
    [Fact] void should_read_a_branch_of_a_rehearsal_through_the_rehearsal() => BranchScope.ForBranch("tenant-a", "Staging", "run-1").OriginNamespace.Value.ShouldEqual("tenant-a~staging");
    [Fact] void should_see_a_branch_of_a_rehearsal_through_the_rehearsal_and_main() => BranchScope.ForBranch("tenant-a", "Staging", "run-1").Path.Select(_ => _.Value).ShouldContainOnly("tenant-a~staging", "tenant-a");
    [Fact] void should_suffix_rehearsal_read_models_with_the_rehearsal() => BranchScope.ForRehearsal("tenant-a", "Staging").Suffix.Value.ShouldEqual("staging");
    [Fact] void should_suffix_a_branch_of_main_with_the_branch() => BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").Suffix.ShouldEqual(_run);
    [Fact] void should_suffix_a_branch_of_a_rehearsal_with_the_rehearsal_and_the_branch() => BranchScope.ForBranch("tenant-a", "Staging", "run-1").Suffix.ShouldEqual(new BranchSuffix($"staging~{_run.Value}"));
    [Fact] void should_refuse_a_namespace_that_is_already_scoped() => Catch.Exception(() => BranchScope.ForRehearsal("tenant-a~staging", "Other")).ShouldBeOfExactType<InvalidBranchScope>();
}
