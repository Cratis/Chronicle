// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal;

public class and_it_is_dropped_on_sqlite : given.a_rehearsal_on_sqlite
{
    bool _existsAfterDrop;
    int _rowsWhenUsedAgain;
    ulong _main;

    async Task Because()
    {
        var checkpoint = NamespaceDropCheckpoint.For(_rehearsal);
        await _database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));
        _existsAfterDrop = await _database.NamespaceDatabaseExists(Store, _rehearsal);
        _main = await SequenceNumberIn(Namespace);
        await using var rehearsal = await _database.Namespace(Store, _rehearsal);
        _rowsWhenUsedAgain = await rehearsal.DbContext.EventSequences.CountAsync();
    }

    [Fact] void should_drop_the_rehearsal_s_database() => _existsAfterDrop.ShouldBeFalse();
    [Fact] void should_keep_main_s_rows() => _main.ShouldEqual(42UL);
    [Fact] void should_start_empty_when_used_again() => _rowsWhenUsedAgain.ShouldEqual(0);
}
