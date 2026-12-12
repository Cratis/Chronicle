// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_getting_a_histogram;

[Collection(PostgreSqlCollection.Name)]
public class on_postgresql(PostgreSqlFixture fixture) : conformance
{
    string? _connectionString;
    given.EventSequenceStorageHost? _host;

    async Task Destroy()
    {
        _host?.Dispose();
        if (_connectionString is not null) await fixture.DropDatabase(_connectionString);
    }

    protected override async Task<IEventSequenceStorage> OpenStorage()
    {
        _connectionString ??= await fixture.CreateDatabase();
        return (_host ??= given.EventSequenceStorageHost.ForPostgreSql(_connectionString, Identities, EventTypes)).Open();
    }

    protected override DateTimeOffset Stored(DateTimeOffset occurred) => occurred.ToUniversalTime();
}
