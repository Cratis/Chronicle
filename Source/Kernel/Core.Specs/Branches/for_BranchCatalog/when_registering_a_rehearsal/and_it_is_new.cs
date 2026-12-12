// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_registering_a_rehearsal;

public class and_it_is_new : given.a_branch_catalog
{
    BranchDescriptor _rehearsal;

    async Task Because() => _rehearsal = await _catalog.RegisterRehearsal("Staging", false);

    [Fact] void should_be_a_rehearsal() => _rehearsal.Kind.ShouldEqual(BranchKind.Rehearsal);
    [Fact] void should_not_allow_merging_unless_asked() => _rehearsal.AllowMerge.ShouldBeFalse();
    [Fact] void should_record_the_registration() => _appended.ShouldContainOnly(new RehearsalRegistered("Staging", false));
    [Fact] void should_prepare_its_storage_in_the_namespace() => _eventStoreStorage.Received().GetNamespace(BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace);
    [Fact] void should_prepare_its_storage() => _branchNamespaceStorage.Received(1).PrepareBranchStorage();
    [Fact] void should_not_sweep_because_rehearsals_have_no_lease() => _silo.ReminderRegistry.Mock.Invocations.ShouldBeEmpty();
}
