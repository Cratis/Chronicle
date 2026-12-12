// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal;

public class and_it_is_dropped_on_sqlite : given.a_rehearsal_on_sqlite
{
    [Fact]
    async Task should_drop_only_the_rehearsal_s_tables_and_recreate_them_empty_when_used_again()
    {
        var checkpoint = NamespaceDropCheckpoint.For(_rehearsal);
        await _database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));

        var tables = await Tables(_mainFile);
        tables.ShouldNotContain(_ => _.EndsWith("~staging", StringComparison.Ordinal));
        (await _database.NamespaceDatabaseExists(Store, _rehearsal)).ShouldBeFalse();
        await using var main = await _database.Namespace(Store, Namespace);
        (await main.DbContext.EventSequences.SingleAsync()).SequenceNumber.ShouldEqual(42UL);
        await using var rehearsal = await _database.Namespace(Store, _rehearsal);
        (await rehearsal.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }
}
