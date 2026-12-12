// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchScope;

public class when_reading_a_namespace : Specification
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");
    static readonly BranchScope _branchOfMain = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    static readonly BranchScope _branchOfRehearsal = BranchScope.ForBranch("tenant-a", "Staging", "run-1");

    [Fact] void should_find_no_scope_in_main() => BranchScope.FromNamespace("tenant-a").ShouldBeNull();
    [Fact] void should_read_back_a_rehearsal() => BranchScope.FromNamespace(_rehearsal.ScopedNamespace).ShouldEqual(_rehearsal);
    [Fact] void should_read_back_a_branch_of_main() => BranchScope.FromNamespace(_branchOfMain.ScopedNamespace).ShouldEqual(_branchOfMain);
    [Fact] void should_read_back_a_branch_of_a_rehearsal() => BranchScope.FromNamespace(_branchOfRehearsal.ScopedNamespace).ShouldEqual(_branchOfRehearsal);
    [Fact] void should_refuse_main_as_a_rehearsal() => BranchScope.TryParse("tenant-a~main", out _).ShouldBeFalse();
    [Fact] void should_refuse_a_rehearsal_that_is_not_lowercased() => BranchScope.TryParse("tenant-a~Staging", out _).ShouldBeFalse();
    [Fact] void should_refuse_a_branch_suffix_of_the_wrong_length() => BranchScope.TryParse("tenant-a~main~abc", out _).ShouldBeFalse();
    [Fact] void should_refuse_a_branch_on_a_branch() => BranchScope.TryParse($"{_branchOfMain.ScopedNamespace}~abcdefghij", out _).ShouldBeFalse();
    [Fact] void should_refuse_a_missing_namespace() => BranchScope.TryParse("~staging", out _).ShouldBeFalse();
    [Fact] void should_find_the_rehearsal_events_of_a_branch_of_a_rehearsal_belong_to() => BranchScope.RehearsalOf(_branchOfRehearsal.ScopedNamespace)!.Value.ShouldEqual("staging");
    [Fact] void should_find_no_rehearsal_for_a_branch_of_main() => BranchScope.RehearsalOf(_branchOfMain.ScopedNamespace).ShouldBeNull();
    [Fact] void should_throw_for_a_malformed_scoped_name() => Catch.Exception(() => BranchScope.FromNamespace("tenant-a~~")).ShouldBeOfExactType<InvalidBranchScope>();
}
