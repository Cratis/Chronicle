// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.for_UniqueConstraintsStorage;

public class when_running_the_sqlite_claim_contract : UniqueConstraintsStorageSqlContract
{
    SqliteConnection _connection;

    protected override async Task<string> CreateDatabase()
    {
        _connection = new SqliteConnection($"DataSource=claims-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False");
        await _connection.OpenAsync();
        return _connection.ConnectionString;
    }

    protected override DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) => builder.UseSqlite(connectionString);

    protected override Task DestroyStorage() => _connection.DisposeAsync().AsTask();
}
