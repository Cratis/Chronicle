// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.MongoDB.for_DatabaseNames;

public class when_getting_the_event_sequence_database_name_of_a_rehearsal_or_branch : Specification
{
    [Fact] void should_give_a_rehearsal_a_database_of_its_own() => DatabaseNames.ForEventStoreNamespace("shop", BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace).ShouldEqual("shop+es+tenant-a~staging");
    [Fact] void should_use_the_namespace_database_for_a_branch_of_main() => DatabaseNames.ForEventStoreNamespace("shop", BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "simulation-1").ScopedNamespace).ShouldEqual("shop+es+tenant-a");
    [Fact] void should_use_the_rehearsal_s_database_for_a_branch_of_a_rehearsal() => DatabaseNames.ForEventStoreNamespace("shop", BranchScope.ForBranch("tenant-a", "Staging", "simulation-1").ScopedNamespace, "test-").ShouldEqual("test-shop+es+tenant-a~staging");
    [Fact] void should_leave_main_unchanged() => DatabaseNames.ForEventStoreNamespace("shop", "tenant-a").ShouldEqual("shop+es+tenant-a");
}
