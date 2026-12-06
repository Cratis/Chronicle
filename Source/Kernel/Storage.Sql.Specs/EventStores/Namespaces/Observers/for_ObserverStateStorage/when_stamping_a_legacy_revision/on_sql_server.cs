// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving_with_a_revision.and_the_record_is_legacy_unversioned;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_stamping_a_legacy_revision;

[Collection(SqlServerCollection.Name)]
public class on_sql_server(SqlServerFixture fixture) : conformance
{
    string _connectionString;

    protected override async Task PrepareDatabase()
    {
        _connectionString = await fixture.CreateDatabase();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    protected override NamespaceDbContext CreateContext() => new(SpecDbContextOptions.Kernel<NamespaceDbContext>(_connectionString));

    Task Destroy() => fixture.QueueDatabaseDrop(_connectionString);
}
