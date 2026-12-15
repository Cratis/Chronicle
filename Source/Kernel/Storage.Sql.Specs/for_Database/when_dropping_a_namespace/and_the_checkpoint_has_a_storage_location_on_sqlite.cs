// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

public class and_the_checkpoint_has_a_storage_location_on_sqlite : given.a_sqlite_database
{
    const string Store = "store";

    [Theory]
    [InlineData("tenant", "tenant")]
    [InlineData("tenant~qa", "tenant~qa")]
    [InlineData("tenant~main~abcdefghij", "tenant")]
    [InlineData("tenant~qa~abcdefghij", "tenant~qa")]
    public async Task should_use_the_legacy_file_for_generation_zero(string logical, string location)
    {
        var database = CreateDatabase(_connectionString, separateRecreatedNamespaceData: true);
        await using var store = await database.EventStore(Store);
        await using var scope = await database.Namespace(Store, logical);
        var connection = new SqliteConnectionStringBuilder(scope.DbContext.Database.GetConnectionString());

        connection.DataSource.ShouldEqual(Path.Combine(_directory, $"cluster+es+{Store}+{location}.db"));
    }

    [Fact]
    public async Task should_use_the_old_checkpoint_without_dropping_the_recreated_file()
    {
        var database = CreateDatabase(_connectionString, separateRecreatedNamespaceData: true);
        EventStoreNamespaceName name = "tenant";
        var lifecycles = new NamespaceLifecycleStorage(() => database.EventStore(Store));
        var old = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with { DataGeneration = 1, StorageName = "tenant~#1" };
        (await lifecycles.TryWrite(name, null, old)).ShouldBeTrue();
        await using (var scope = await database.Namespace(Store, name)) { }
        var current = old with { Revision = 2, DataGeneration = 2, StorageName = "tenant~#2", Incarnation = NamespaceIncarnationId.New() };
        (await lifecycles.TryWrite(name, old.Revision, current)).ShouldBeTrue();
        await using (var scope = await database.Namespace(Store, name)) { }
        var checkpoint = NamespaceDropCheckpoint.For(name) with { StorageName = old.StorageName, DataGeneration = old.DataGeneration, Incarnation = old.Incarnation };

        (await database.NamespaceDatabaseExists(Store, checkpoint)).ShouldBeTrue();
        await database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));

        (await database.NamespaceDatabaseExists(Store, checkpoint)).ShouldBeFalse();
        (await database.NamespaceDatabaseExists(Store, name)).ShouldBeTrue();
    }
}
