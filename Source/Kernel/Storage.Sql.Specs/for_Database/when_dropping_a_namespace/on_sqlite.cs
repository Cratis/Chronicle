// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

public class on_sqlite : given.a_sqlite_database
{
    const string Store = "orders";
    const string Namespace = "tenant";
    NamespaceLifecycle _checkpoint;
    string _file;

    async Task Establish()
    {
        await using (var cluster = await _database.Cluster()) { }
        await using var tenant = await _database.Namespace(Store, Namespace);
        _file = new SqliteConnectionStringBuilder(tenant.DbContext.Database.GetConnectionString()).DataSource;
        _checkpoint = NamespaceDropCheckpoint.For(Namespace);
    }

    [Fact]
    async Task should_drop_its_own_file_and_recreate_its_tables_when_used_again()
    {
        var lifecycles = NamespaceDropCheckpoint.StorageFor(_checkpoint);
        var filesBefore = Directory.GetFiles(_directory).Where(file => file != _file && file.EndsWith(".db", StringComparison.Ordinal)).ToArray();

        await _database.DropNamespace(Store, _checkpoint, lifecycles);
        await _database.DropNamespace(Store, _checkpoint, lifecycles);

        File.Exists(_file).ShouldBeFalse();
        (await _database.NamespaceDatabaseExists(Store, Namespace)).ShouldBeFalse();
        filesBefore.ShouldEachConformTo(File.Exists);
        await using var recreated = await _database.Namespace(Store, Namespace);
        (await recreated.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }

    [Theory]
    [InlineData("incarnation")]
    [InlineData("operation")]
    [InlineData("stage")]
    [InlineData("recovery")]
    async Task should_leave_the_file_when_the_issuing_checkpoint_is_no_longer_current(string changed)
    {
        var current = changed switch
        {
            "incarnation" => _checkpoint with { Incarnation = NamespaceIncarnationId.New() },
            "operation" => _checkpoint with { OperationId = Guid.NewGuid() },
            "stage" => _checkpoint with { Stage = NamespaceRemovalStage.VerifyDropped },
            _ => _checkpoint with { Status = NamespaceLifecycleStatus.RecoveryRequired },
        };
        await _database.DropNamespace(Store, _checkpoint, NamespaceDropCheckpoint.StorageFor(current));
        File.Exists(_file).ShouldBeTrue();
    }

    [Fact]
    async Task should_leave_a_differently_cased_file()
    {
        var differentlyCased = NamespaceDropCheckpoint.For("Tenant");
        await _database.DropNamespace(Store, differentlyCased, NamespaceDropCheckpoint.StorageFor(differentlyCased));
        File.Exists(_file).ShouldBeTrue();
        (await _database.NamespaceDatabaseExists(Store, differentlyCased.Namespace)).ShouldBeFalse();
    }

    [Fact]
    async Task should_leave_a_file_shared_with_an_event_store()
    {
        const string sharedNamespace = "shared-tenant";
        const string sharedStore = $"{Store}+{sharedNamespace}";
        await using (var cluster = await _database.Cluster())
        {
            cluster.DbContext.EventStores.Add(new() { Name = sharedStore });
            await cluster.DbContext.SaveChangesAsync();
        }
        string storeFile;
        await using (var store = await _database.EventStore(sharedStore))
        {
            storeFile = new SqliteConnectionStringBuilder(store.DbContext.Database.GetConnectionString()).DataSource;
        }
        var checkpoint = NamespaceDropCheckpoint.For(sharedNamespace);

        await _database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));
        File.Exists(storeFile).ShouldBeTrue();
        (await _database.NamespaceDatabaseExists(Store, sharedNamespace)).ShouldBeFalse();
    }
}
