// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal_whose_database_collides_with_production : given.a_rehearsal_to_discard
{
    Exception? _error;

    void Establish() => _eventStoreStorage.GetNamespaceDatabaseName(_scope.Namespace).Returns(_database);

    async Task Because() => _error = await Catch.Exception(() => Discard());

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<RehearsalDiscardTargetCollision>();
    [Fact] void should_keep_the_database() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_record_no_discard() => _appended.OfType<RehearsalDiscarded>().ShouldBeEmpty();
}
