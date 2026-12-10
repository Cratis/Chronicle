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

        var removable = CreateDatabase(); // Ownership must survive a new storage instance.
        await removable.DropNamespace(Store, _checkpoint, lifecycles);
        await removable.DropNamespace(Store, _checkpoint, lifecycles);

        File.Exists(_file).ShouldBeFalse();
        (await removable.NamespaceDatabaseExists(Store, Namespace)).ShouldBeFalse();
        filesBefore.ShouldEachConformTo(File.Exists);
        await using var recreated = await removable.Namespace(Store, Namespace);
        (await recreated.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }

    [Fact]
    async Task should_keep_another_namespace_database_named_like_a_wal_sidecar()
    {
        var connectionString = new SqliteConnectionStringBuilder(_connectionString) { DataSource = Path.Combine(_directory, "extensionless") }.ConnectionString;
        var database = CreateDatabase(connectionString);
        string target;
        string other;
        await using (var tenant = await database.Namespace(Store, Namespace))
        {
            target = new SqliteConnectionStringBuilder(tenant.DbContext.Database.GetConnectionString()).DataSource;
        }
        await using (var tenant = await database.Namespace(Store, $"{Namespace}-wal"))
        {
            other = new SqliteConnectionStringBuilder(tenant.DbContext.Database.GetConnectionString()).DataSource;
        }
        other.ShouldEqual($"{target}-wal");

        await database.DropNamespace(Store, _checkpoint, NamespaceDropCheckpoint.StorageFor(_checkpoint));

        File.Exists(target).ShouldBeFalse();
        File.Exists(other).ShouldBeTrue();
        await using var survivor = await database.Namespace(Store, $"{Namespace}-wal");
        (await survivor.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }

    [Fact]
    async Task should_retain_an_adopted_file_at_the_name_of_a_dropped_database()
    {
        const string adoptedNamespace = "adopted";
        string file;
        await using (var scope = await _database.Namespace(Store, adoptedNamespace))
        {
            file = new SqliteConnectionStringBuilder(scope.DbContext.Database.GetConnectionString()).DataSource;
        }
        var checkpoint = NamespaceDropCheckpoint.For(adoptedNamespace);
        var lifecycles = NamespaceDropCheckpoint.StorageFor(checkpoint);
        await _database.DropNamespace(Store, checkpoint, lifecycles);
        await using (var existing = Context(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ConnectionString))
        {
            await existing.Database.MigrateAsync();
        }
        var database = CreateDatabase();
        await using (var adopted = await database.Namespace(Store, adoptedNamespace))
        {
            (await adopted.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
        }

        await database.DropNamespace(Store, checkpoint, lifecycles);

        File.Exists(file).ShouldBeTrue();
        (await database.NamespaceDatabaseExists(Store, adoptedNamespace)).ShouldBeFalse();
    }

    [Fact]
    async Task should_keep_the_file_when_forgotten_and_recreate_tables_after_an_external_drop()
    {
        await _database.ForgetNamespace(Store, Namespace);
        File.Exists(_file).ShouldBeTrue();

        // Model a drop completed elsewhere (another node, or an operator) that this node only learns about by forgetting.
        SqliteConnection.ClearAllPools();
        File.Delete(_file);
        await _database.ForgetNamespace(Store, Namespace);

        await using var recreated = await _database.Namespace(Store, Namespace);
        (await recreated.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
    }

    [Fact]
    async Task should_forget_an_adopted_database_without_creation_proof()
    {
        const string adoptedNamespace = "adopted-forgotten";
        string file;
        await using (var scope = await _database.Namespace(Store, adoptedNamespace))
        {
            file = new SqliteConnectionStringBuilder(scope.DbContext.Database.GetConnectionString()).DataSource;
        }
        var checkpoint = NamespaceDropCheckpoint.For(adoptedNamespace);
        await _database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));
        await using (var existing = Context(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ConnectionString))
        {
            await existing.Database.MigrateAsync();
        }
        var database = CreateDatabase();
        await using (var adopted = await database.Namespace(Store, adoptedNamespace))
        {
            (await adopted.DbContext.EventSequences.CountAsync()).ShouldEqual(0);
        }

        SqliteConnection.ClearAllPools();
        File.Delete(file);
        await database.ForgetNamespace(Store, adoptedNamespace);

        await using var recreated = await database.Namespace(Store, adoptedNamespace);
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
