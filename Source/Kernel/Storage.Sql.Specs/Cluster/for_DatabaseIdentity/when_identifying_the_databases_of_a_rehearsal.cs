// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_DatabaseIdentity;

public class when_identifying_the_databases_of_a_rehearsal : Specification
{
    static readonly string _rehearsal = BranchScope.ForRehearsal("tenant", "Staging").ScopedNamespace.Value;
    static readonly string _branchOfRehearsal = BranchScope.ForBranch("tenant", "Staging", "run-1").ScopedNamespace.Value;
    static readonly string _branchOfMain = BranchScope.ForBranch("tenant", BranchOrigin.Main, "run-1").ScopedNamespace.Value;

    DatabaseIdentity _rehearsalEvents;
    DatabaseIdentity _branchOfRehearsalEvents;
    DatabaseIdentity _branchOfMainEvents;
    DatabaseIdentity _rehearsalReadModels;

    void Because()
    {
        _rehearsalEvents = new(DatabaseKind.Namespace, "orders", _rehearsal);
        _branchOfRehearsalEvents = new(DatabaseKind.Namespace, "orders", _branchOfRehearsal);
        _branchOfMainEvents = new(DatabaseKind.Namespace, "orders", _branchOfMain);
        _rehearsalReadModels = new(DatabaseKind.ReadModels, "orders", _rehearsal);
    }

    [Fact] void should_give_the_rehearsal_an_event_store_database_of_its_own() => _rehearsalEvents.LogicalName("cluster").ShouldEqual("cluster+es+orders+tenant~staging");
    [Fact] void should_keep_a_branch_of_the_rehearsal_in_the_rehearsal_s_database() => _branchOfRehearsalEvents.ShouldEqual(_rehearsalEvents);
    [Fact] void should_keep_a_branch_of_main_in_the_namespace_s_database() => _branchOfMainEvents.ShouldEqual(new DatabaseIdentity(DatabaseKind.Namespace, "orders", "tenant"));
    [Fact] void should_keep_the_rehearsal_s_read_models_in_the_namespace_s_read_model_database() => _rehearsalReadModels.ShouldEqual(new DatabaseIdentity(DatabaseKind.ReadModels, "orders", "tenant"));
    [Fact] void should_keep_the_rehearsal_s_suffix_for_shortening_its_name() => _rehearsalEvents.RehearsalSuffix().ShouldEqual(new BranchSuffix("staging"));
    [Fact] void should_name_the_rehearsal_s_database_after_the_namespace_s() => _rehearsalEvents.WithoutRehearsal().ShouldEqual(new DatabaseIdentity(DatabaseKind.Namespace, "orders", "tenant"));
    [Fact] void should_not_suffix_the_namespace_s_own_database() => new DatabaseIdentity(DatabaseKind.Namespace, "orders", "tenant").RehearsalSuffix().ShouldEqual(BranchSuffix.None);
}
