// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_registering_a_rehearsal;

public class and_its_storage_cannot_be_prepared : given.a_branch_catalog
{
    static readonly InvalidOperationException _refusal = new("the rehearsal's event store database name is too long");
    Exception _error;

    void Establish() => _branchNamespaceStorage.PrepareBranchStorage().Returns(Task.FromException(_refusal));

    async Task Because() => _error = await Catch.Exception(() => _catalog.RegisterRehearsal("Staging", false));

    [Fact] void should_refuse_the_registration() => _error.ShouldEqual(_refusal);
    [Fact] void should_not_record_the_registration() => _appended.ShouldBeEmpty();
    [Fact] async Task should_not_keep_the_rehearsal_in_the_catalog() => (await _storage.GetOpen()).ShouldBeEmpty();
}
