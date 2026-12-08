// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage.given;

public class a_sqlite_identity_store : Specification, IDisposable
{
    SqliteConnection _connection;
    string _connectionString;

    protected IDatabase Database { get; private set; }
    protected IdentityStorage Storage { get; private set; }

    public void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    protected NamespaceDbContext CreateContext() => new(new DbContextOptionsBuilder<NamespaceDbContext>().UseSqlite(_connectionString).AddConceptAsSupport().WithoutServiceProviderCaching().Options);

    async Task Establish()
    {
        _connectionString = $"DataSource=identities-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _connection = new SqliteConnection(_connectionString);
        await _connection.OpenAsync();
        await using (var context = CreateContext())
        {
            await context.Database.EnsureCreatedAsync();
        }
        Database = Substitute.For<IDatabase>();
        Database.Namespace("store", "tenant").Returns(_ => Task.FromResult(new DbContextScope<NamespaceDbContext>(CreateContext(), () => { })));
        Storage = new IdentityStorage("store", "tenant", Database);
    }
}
