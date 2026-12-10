// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

[Collection(SqlServerCollection.Name)]
public class on_sql_server(SqlServerFixture fixture) : given.a_sql_server_database(fixture)
{
    [Fact]
    async Task should_remove_only_the_exact_database_and_recreate_its_tables_when_used_again()
    {
        string physical;
        await using (var scope = await Database.Namespace(Store, Namespace))
        {
            physical = scope.DbContext.Database.GetDbConnection().Database;
        }
        var catalog = new SqlDatabaseCatalog(ConnectionString);
        await catalog.Drop(physical.ToUpperInvariant(), () => Task.FromResult(true));
        (await catalog.ExistsExactly(physical)).ShouldBeTrue();
        var checkpoint = NamespaceDropCheckpoint.For(Namespace);
        var lifecycles = NamespaceDropCheckpoint.StorageFor(checkpoint);
        var target = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = physical, Pooling = false };
        await using var heldSession = new SqlConnection(target.ConnectionString);
        await heldSession.OpenAsync();

        await Database.DropNamespace(Store, checkpoint, lifecycles);
        await Database.DropNamespace(Store, checkpoint, lifecycles);

        (await Database.NamespaceDatabaseExists(Store, Namespace)).ShouldBeFalse();
        (await catalog.ExistsExactly(physical)).ShouldBeFalse();
        (await catalog.ExistsExactly(new SqlConnectionStringBuilder(ConnectionString).InitialCatalog)).ShouldBeTrue();
        await using var recreated = await Database.Namespace(Store, Namespace);
        (await recreated.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }
}
