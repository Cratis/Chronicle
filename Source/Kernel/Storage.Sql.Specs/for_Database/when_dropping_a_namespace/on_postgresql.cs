// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

[Collection(PostgreSqlCollection.Name)]
public class on_postgresql(PostgreSqlFixture fixture) : given.a_postgresql_database(fixture)
{
    [Fact]
    async Task should_remove_only_the_bound_database_and_keep_its_binding()
    {
        await SeedStore(Store);
        await using (var scope = await Database.EventStore(Store)) { }
        await using (var scope = await Database.Namespace(Store, Namespace)) { }
        await using (var scope = await Database.Namespace(Store, "other")) { }
        await ProvisionPrimaryTable();
        var physical = await Binding(DatabaseKind.Namespace, Store, Namespace);
        var preserved = new[]
        {
            new NpgsqlConnectionStringBuilder(ConnectionString).Database!,
            await Binding(DatabaseKind.EventStore, Store, EventStoreNamespaceName.Default),
            await Binding(DatabaseKind.Namespace, Store, "other"),
            await Binding(DatabaseKind.ReadModels, Store, Namespace),
        };
        var checkpoint = NamespaceDropCheckpoint.For(Namespace);
        var lifecycles = NamespaceDropCheckpoint.StorageFor(checkpoint);

        await Database.DropNamespace(Store, checkpoint, lifecycles);
        await Database.DropNamespace(Store, checkpoint, lifecycles);

        var databases = await PhysicalDatabases();
        databases.ShouldNotContain(physical);
        preserved.ShouldEachConformTo(databases.Contains);
        (await Database.NamespaceDatabaseExists(Store, Namespace)).ShouldBeFalse();
        (await Binding(DatabaseKind.Namespace, Store, Namespace)).ShouldEqual(physical);
        await using var recreated = await Database.Namespace(Store, Namespace);
        (await recreated.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }

    [Fact]
    async Task should_retain_an_existing_database_adopted_through_a_binding()
    {
        const string adopted = "adopted";
        var physical = $"{new NpgsqlConnectionStringBuilder(ConnectionString).Database}_adopted";
        await CreateLegacyDatabase(physical);
        await using (var cluster = await Database.Cluster())
        {
            cluster.DbContext.DatabaseNames.Add(new() { Kind = DatabaseKind.Namespace, EventStore = Store, Namespace = adopted, PhysicalName = physical });
            await cluster.DbContext.SaveChangesAsync();
        }
        await using (var scope = await Database.Namespace(Store, adopted))
        {
            scope.DbContext.Database.GetDbConnection().Database.ShouldEqual(physical);
        }
        var checkpoint = NamespaceDropCheckpoint.For(adopted);

        await Database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));

        (await PhysicalDatabases()).ShouldContain(physical);
        (await Database.NamespaceDatabaseExists(Store, adopted)).ShouldBeFalse();
    }

    [Fact]
    async Task should_fail_clearly_when_the_maintenance_login_cannot_drop()
    {
        var login = $"spec_login_{Guid.NewGuid():N}";
        var password = Guid.NewGuid().ToString("N");
        await Execute(ConnectionString, $"CREATE ROLE {login} LOGIN PASSWORD '{password}' NOCREATEDB");
        try
        {
            var maintenance = new NpgsqlConnectionStringBuilder(ConnectionString) { Username = login, Password = password, Pooling = false };
            var catalog = new SqlDatabaseCatalog(maintenance.ConnectionString);
            await Assert.ThrowsAsync<NamespaceDatabaseCouldNotBeDropped>(() => catalog.Drop(maintenance.Database!, () => Task.FromResult(true)));
            (await catalog.ExistsExactly(maintenance.Database!)).ShouldBeTrue();
        }
        finally
        {
            await Execute(ConnectionString, $"DROP ROLE {login}");
        }
    }
}
