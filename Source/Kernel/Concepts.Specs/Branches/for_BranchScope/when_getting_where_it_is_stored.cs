// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchScope;

public class when_getting_where_it_is_stored : Specification
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");
    static readonly BranchScope _branchOfMain = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    static readonly BranchScope _branchOfRehearsal = BranchScope.ForBranch("tenant-a", "Staging", "run-1");

    [Fact] void should_store_a_rehearsal_in_its_namespace() => BranchScope.StorageNamespaceOf(_rehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_store_a_branch_of_a_rehearsal_in_its_namespace() => BranchScope.StorageNamespaceOf(_branchOfRehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_store_main_in_itself() => BranchScope.StorageNamespaceOf("tenant-a").ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_suffix_a_rehearsal_readably() => BranchScope.SuffixOf(_rehearsal.ScopedNamespace).ShouldEqual(new BranchSuffix("staging"));
    [Fact] void should_suffix_a_branch_of_main_with_its_own_suffix() => BranchScope.SuffixOf(_branchOfMain.ScopedNamespace).ShouldEqual(BranchSuffix.For(new BranchId("run-1")));
    [Fact] void should_suffix_a_branch_of_a_rehearsal_with_both() => BranchScope.SuffixOf(_branchOfRehearsal.ScopedNamespace).ShouldEqual(BranchSuffix.For("Staging", "run-1"));
    [Fact] void should_not_suffix_main() => BranchScope.SuffixOf("tenant-a").ShouldEqual(BranchSuffix.None);
}
