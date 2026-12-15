// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_without_exclusive_database_ownership : given.a_rehearsal_to_discard
{
    readonly InvalidOperationException _collision = new();
    Exception? _error;

    void Establish() => _storage.VerifyRehearsalDatabaseOwnership("shop", _scope.ScopedNamespace, _database)
        .Returns(Task.FromException(_collision));

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_surface_the_ownership_refusal() => _error.ShouldEqual(_collision);
    [Fact] void should_keep_the_database_and_read_models() => (_namespaceExists && _containers.Contains("orders~staging")).ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
