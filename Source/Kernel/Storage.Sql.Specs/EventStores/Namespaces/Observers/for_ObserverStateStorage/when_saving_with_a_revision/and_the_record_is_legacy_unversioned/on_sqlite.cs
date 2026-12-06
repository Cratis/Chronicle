// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving_with_a_revision.and_the_record_is_legacy_unversioned;

public class on_sqlite : conformance
{
    readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override async Task PrepareDatabase()
    {
        await _connection.OpenAsync();
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
    }

    protected override NamespaceDbContext CreateContext() => new(new DbContextOptionsBuilder<NamespaceDbContext>()
        .UseSqlite(_connection).AddConceptAsSupport().WithoutServiceProviderCaching().Options);

    async Task Destroy() => await _connection.DisposeAsync();
}
