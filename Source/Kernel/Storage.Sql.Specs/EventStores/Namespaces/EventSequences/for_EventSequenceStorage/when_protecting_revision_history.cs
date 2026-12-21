// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sequences.for_AppendedEvent;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Encryption.for_EncryptionKeyStorage.given;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_protecting_revision_history;

public abstract class a_sql_provider(KeyStoreHarness keys, string provider) : when_reading_protected_revision_history
{
    readonly SqlEventSequenceWindowHarness _harness = new();

    protected override async Task<(IEventSequenceStorage Sequence, IEncryptionKeyStorage Keys)> CreateStorage(IEventTypesStorage eventTypes)
    {
        await keys.Initialize();
        return (await _harness.CreateStorage(_store, _namespace, eventTypes, provider, keys.ConnectionString), keys.Storage);
    }

    async Task Destroy()
    {
        _harness.Dispose();
        await keys.DisposeAsync();
    }
}

[PerFactSpecificationLifecycle]
[Collection(PostgreSqlCollection.Name)]
public class on_postgresql(PostgreSqlFixture fixture) : a_sql_provider(new("postgresql", fixture.CreateDatabase, fixture.DropDatabase), "PostgreSQL");

[PerFactSpecificationLifecycle]
[Collection(SqlServerCollection.Name)]
public class on_sql_server(SqlServerFixture fixture) : a_sql_provider(new("sql_server", fixture.CreateDatabase, fixture.DropDatabase), "SQLServer");

[PerFactSpecificationLifecycle]
public class on_sqlite() : a_sql_provider(a_key_store.Sqlite(), "SQLite");
