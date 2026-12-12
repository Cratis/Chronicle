// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchScope;

public class when_getting_where_it_is_stored : Specification
{
    static readonly BranchScope _rehearsal = BranchScope.ForRehearsal("tenant-a", "Staging");
    static readonly BranchScope _branchOfMain = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    static readonly BranchScope _branchOfRehearsal = BranchScope.ForBranch("tenant-a", "Staging", "run-1");

    [Fact] void should_store_the_events_of_a_rehearsal_in_a_database_of_its_own() => BranchScope.EventStoreNamespaceOf(_rehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a~staging"));
    [Fact] void should_store_the_events_of_a_branch_of_a_rehearsal_in_the_rehearsal_s_database() => BranchScope.EventStoreNamespaceOf(_branchOfRehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a~staging"));
    [Fact] void should_store_the_events_of_a_branch_of_main_in_the_namespace_s_database() => BranchScope.EventStoreNamespaceOf(_branchOfMain.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_store_the_events_of_main_in_itself() => BranchScope.EventStoreNamespaceOf("tenant-a").ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_not_suffix_the_event_store_collections_of_a_rehearsal() => BranchScope.EventStoreSuffixOf(_rehearsal.ScopedNamespace).ShouldEqual(BranchSuffix.None);
    [Fact] void should_suffix_the_event_store_collections_of_a_branch_of_main_with_its_own_suffix() => BranchScope.EventStoreSuffixOf(_branchOfMain.ScopedNamespace).ShouldEqual(BranchSuffix.For(new BranchId("run-1")));
    [Fact] void should_suffix_the_event_store_collections_of_a_branch_of_a_rehearsal_with_its_own_suffix_only() => BranchScope.EventStoreSuffixOf(_branchOfRehearsal.ScopedNamespace).ShouldEqual(BranchSuffix.For(new BranchId("run-1")));
    [Fact] void should_not_suffix_the_event_store_collections_of_main() => BranchScope.EventStoreSuffixOf("tenant-a").ShouldEqual(BranchSuffix.None);
    [Fact] void should_keep_the_read_models_of_a_rehearsal_in_its_namespace() => BranchScope.ReadModelsNamespaceOf(_rehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_keep_the_read_models_of_a_branch_of_a_rehearsal_in_its_namespace() => BranchScope.ReadModelsNamespaceOf(_branchOfRehearsal.ScopedNamespace).ShouldEqual(new EventStoreNamespaceName("tenant-a"));
    [Fact] void should_suffix_the_read_models_of_a_rehearsal_readably() => _rehearsal.Suffix.ShouldEqual(new BranchSuffix("staging"));
    [Fact] void should_suffix_the_read_models_of_a_branch_of_a_rehearsal_with_both() => _branchOfRehearsal.Suffix.ShouldEqual(BranchSuffix.For("Staging", "run-1"));
}
