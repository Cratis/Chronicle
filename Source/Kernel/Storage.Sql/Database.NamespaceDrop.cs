// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>The part of <see cref="Database"/> that removes a Chronicle-owned namespace database.</content>
public partial class Database
{
    /// <summary>Drops the data owned by the persisted removal checkpoint, without releasing its database name binding.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="removal">The checkpoint which issued this drop.</param>
    /// <param name="lifecycles">Durable lifecycle storage in the event store database.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task DropNamespace(EventStoreName store, NamespaceLifecycle removal, INamespaceLifecycleStorage lifecycles)
    {
        var identity = new DatabaseIdentity(DatabaseKind.Namespace, store.Value, removal.Namespace.Value);
        var logger = serviceProvider.GetService<ILogger<Database>>() ?? NullLogger<Database>.Instance;
        var target = await FindDropTarget(identity, logger);
        if (target is null) return;

        var connections = new HashSet<string>(target.Connections, StringComparer.Ordinal);
        foreach (var connection in _ensuredDatabaseKeys.Keys)
        {
            if (TargetsDropDatabase(connection, target)) connections.Add(connection);
        }
        var locks = connections.Order(StringComparer.Ordinal).Select(DatabaseMigrationLock.For).Distinct().ToArray();
        foreach (var migrationLock in locks) await migrationLock.Semaphore.WaitAsync();
        try
        {
            EvictNamespaceDropCaches(target, connections, locks);
            if (target.Catalog is { } catalog)
            {
                await catalog.Drop(target.Name, StillRemoving);
            }
            else
            {
                await DropSqliteNamespace(target.Name, StillRemoving);
            }
        }
        finally
        {
            try
            {
                EvictNamespaceDropCaches(target, connections, locks);
                _databaseNames.Forget(identity);
            }
            finally
            {
                foreach (var migrationLock in locks) migrationLock.Semaphore.Release();
            }
        }

        async Task<bool> StillRemoving()
        {
            var current = await lifecycles.Get(removal.Namespace);
            if (IsIssuingDrop(current, removal)) return true;

            NamespaceDropSkipped(logger, identity.LogicalName(string.Empty));
            return false;
        }
    }

    /// <summary>Checks for an exact Chronicle-owned database without provisioning or migrating it.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The exact namespace name.</param>
    /// <returns>Whether the namespace's own database exists.</returns>
    internal async Task<bool> NamespaceDatabaseExists(EventStoreName store, EventStoreNamespaceName @namespace)
    {
        var target = await FindDropTarget(new(DatabaseKind.Namespace, store.Value, @namespace.Value));
        return target is not null && (target.Catalog is { } catalog ? await catalog.ExistsExactly(target.Name) : SqliteFiles(target.Name).Any());
    }

    static bool IsIssuingDrop(NamespaceLifecycle? current, NamespaceLifecycle issued) =>
        current is { Status: NamespaceLifecycleStatus.Closing, Stage: NamespaceRemovalStage.Drop, DestructiveAttemptOutstanding: true } &&
        (current.Namespace.Value, current.Revision, current.Incarnation, current.OperationId) ==
        (issued.Namespace.Value, issued.Revision, issued.Incarnation, issued.OperationId);

    static bool HasUnsafeSqliteIdentity(DatabaseIdentity identity) => HasUnsafeFileName(identity.EventStore) || HasUnsafeFileName(identity.Namespace);

    static bool HasUnsafeFileName(string name) => name.IndexOfAny(['+', '/', '\\', '?', '#', '%']) >= 0;

    static string PhysicalDropName(string connection) => connection.GetDatabaseType() switch
    {
        DatabaseType.PostgreSql => new NpgsqlConnectionStringBuilder(connection).Database ?? string.Empty,
        DatabaseType.SqlServer => new SqlConnectionStringBuilder(connection).InitialCatalog,
        DatabaseType.Sqlite => SqliteDropPath(connection),
        _ => string.Empty,
    };

    static string SqliteDropPath(string connection)
    {
        var builder = new SqliteConnectionStringBuilder(connection);
        var source = builder.DataSource;
        if (builder.Mode == SqliteOpenMode.Memory || source.Length == 0) return string.Empty;
        if (source.Contains(":memory:", StringComparison.OrdinalIgnoreCase)) return string.Empty;
        if (source.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return SqliteFileUriPath(source);
        return Path.GetFullPath(ExpandSqliteDataDirectory(source));
    }

    static string SqliteFileUriPath(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.IsFile ? Path.GetFullPath(uri.LocalPath) : string.Empty;

    static string ExpandSqliteDataDirectory(string source)
    {
        const string prefix = "|DataDirectory|";
        if (!source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return source;
        var directory = AppDomain.CurrentDomain.GetData("DataDirectory") as string ?? AppContext.BaseDirectory;
        return Path.Combine(directory, source[prefix.Length..].TrimStart('/', '\\'));
    }

    static IEnumerable<string> SqliteFiles(string path)
    {
        try
        {
            var existing = Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal);
            return new[] { path, $"{path}-wal", $"{path}-shm", $"{path}-journal" }.Where(file => existing.Contains(Path.GetFileName(file)));
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }

    static async Task DropSqliteNamespace(string path, Func<Task<bool>> stillRemoving)
    {
        for (var attempt = 1; ; attempt++)
        {
            var files = SqliteFiles(path).ToArray();
            if (files.Length == 0 || !await stillRemoving()) return;
            try
            {
                foreach (var file in files) File.Delete(file);
                return;
            }
            catch (IOException) when (attempt < 3)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new NamespaceDatabaseCouldNotBeDropped(DatabaseType.Sqlite, Path.GetFileName(path), error);
            }
        }
    }

    static bool TargetsDropDatabase(string connection, NamespaceDropTarget target) =>
        connection.GetDatabaseType() == (target.Catalog?.Provider ?? DatabaseType.Sqlite) &&
        string.Equals(PhysicalDropName(connection), target.Name, StringComparison.Ordinal);

    static void ClearNamespacePool(string connectionString)
    {
        switch (connectionString.GetDatabaseType())
        {
            case DatabaseType.PostgreSql:
                using (var connection = new NpgsqlConnection(connectionString)) NpgsqlConnection.ClearPool(connection);
                break;
            case DatabaseType.SqlServer:
                using (var connection = new SqlConnection(connectionString)) SqlConnection.ClearPool(connection);
                break;
            case DatabaseType.Sqlite:
                using (var connection = new SqliteConnection(connectionString)) SqliteConnection.ClearPool(connection);
                break;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Retained namespace database {Database}: {Reason}")]
    static partial void NamespaceDatabaseRetained(ILogger logger, string database, string reason);

    [LoggerMessage(LogLevel.Warning, "Skipped drop of namespace database {Database}: the issuing removal checkpoint is no longer current")]
    static partial void NamespaceDropSkipped(ILogger logger, string database);

    static async Task<bool> MatchesReservedName(SqlDatabaseCatalog? catalog, string name, string other)
    {
        if (string.Equals(name, other, StringComparison.OrdinalIgnoreCase)) return true;
        return catalog?.Provider == DatabaseType.SqlServer && other.Length > 0 && await catalog.Equal(name, other);
    }

    async Task<NamespaceDropTarget?> FindDropTarget(DatabaseIdentity identity, ILogger? logger = null)
    {
        if (string.Equals(identity.Namespace, EventStoreNamespaceName.Default.Value, StringComparison.OrdinalIgnoreCase)) return null;
        var runtime = await _resolution.Resolve(identity, ConnectionPurpose.Runtime);
        var schema = await _resolution.Resolve(identity, ConnectionPurpose.Schema);
        if (SqlConnectionStrings.OwnsPlacement(runtime) || SqlConnectionStrings.OwnsPlacement(schema)) return Retain("platform-owned placement");

        var configured = options.Value.Storage.ConnectionDetails;
        var derived = ConnectionStringFor(identity.LogicalName(string.Empty));
        if (derived == configured) return Retain("shared cluster placement");

        var catalog = UsesBindings ? new SqlDatabaseCatalog(configured, _resolution.PrepareRawConnection) : null;
        if (catalog is null && HasUnsafeSqliteIdentity(identity)) return Retain("unsafe file placement");

        var connection = catalog is null ? derived : await KnownDropConnection(identity);
        if (connection is null) return null;
        var name = PhysicalDropName(connection);
        if (name.Length == 0 || await IsSharedDropTarget(identity, catalog, name)) return Retain("shared or non-file placement");

        var connections = new[]
        {
            TargetFor(identity, ConnectionPurpose.Runtime, connection, runtime).ConnectionString,
            TargetFor(identity, ConnectionPurpose.Schema, connection, schema).ConnectionString,
        };
        return new(name, catalog, connections);

        NamespaceDropTarget? Retain(string reason)
        {
            if (logger is not null) NamespaceDatabaseRetained(logger, identity.LogicalName(string.Empty), reason);
            return null;
        }
    }

    async Task<string?> KnownDropConnection(DatabaseIdentity identity)
    {
        try
        {
            return await _databaseNames.KnownAsync(identity, () => OpenUnmigratedClusterAsync(ConnectionPurpose.Schema));
        }
        catch (DatabaseNameBindingFailure)
        {
            return null;
        }
    }

    async Task<bool> IsSharedDropTarget(DatabaseIdentity identity, SqlDatabaseCatalog? catalog, string name)
    {
        var reserved = await ReservedDatabaseNames(identity, catalog);
        foreach (var other in reserved)
        {
            if (await MatchesReservedName(catalog, name, other)) return true;
        }
        return catalog is null && SqliteFiles(name).Any() && await IsOtherSqlitePlacement(identity);
    }

    async Task<HashSet<string>> ReservedDatabaseNames(DatabaseIdentity identity, SqlDatabaseCatalog? catalog)
    {
        var configured = options.Value.Storage.ConnectionDetails;
        var names = new HashSet<string>(StringComparer.Ordinal) { PhysicalDropName(configured) };
        var store = DatabaseIdentity.Store(identity.EventStore);
        var storeConnection = catalog is null ? ConnectionStringFor(store.LogicalName(string.Empty)) : await KnownDropConnection(store);
        if (storeConnection is not null) names.Add(PhysicalDropName(storeConnection));
        if (catalog is not null) names.Add(catalog.Provider == DatabaseType.SqlServer ? "master" : "postgres");

        foreach (var purpose in new[] { ConnectionPurpose.Runtime, ConnectionPurpose.Schema })
        {
            var cluster = await ClusterTargetAsync(purpose);
            names.Add(PhysicalDropName(cluster.ConnectionString));
            var placement = await _resolution.Resolve(store, purpose);
            if (SqlConnectionStrings.OwnsPlacement(placement)) names.Add(PhysicalDropName(SqlConnectionStrings.WithPlacement(configured, placement)));
        }
        return names;
    }

    async Task<bool> IsOtherSqlitePlacement(DatabaseIdentity identity)
    {
        // SQLite has no DatabaseNames catalog. The legacy '+'-delimited names can alias another store
        // or a read-model database (whose name has no '+es+' discriminator of its own).
        var combined = $"{identity.EventStore}+{identity.Namespace}";
        var possibleOwners = new[] { combined, "es", $"es+{identity.EventStore}", $"es+{combined}" };
        var target = WithoutCreate(await ClusterTargetAsync(ConnectionPurpose.Schema));
        await using var cluster = new ClusterDbContext(BuildOptions<ClusterDbContext>(target));
        var names = await cluster.EventStores.Select(store => store.Name).ToArrayAsync();
        return names.Any(name => possibleOwners.Contains(name, StringComparer.OrdinalIgnoreCase));
    }

    void EvictNamespaceDropCaches(NamespaceDropTarget target, HashSet<string> connections, DatabaseMigrationLock[] locks)
    {
        foreach (var migrationLock in locks)
        {
            migrationLock.Generation++;
            _migrationGenerations[migrationLock] = migrationLock.Generation;
        }
        EvictOptions(_namespaceOptions);
        EvictOptions(_jobsOptions);
        EvictOptions(_eventSequenceOptions);
        EvictOptions(_uniqueConstraintOptions);
        EvictOptions(_uniqueConstraintValuesOptions);
        foreach (var connection in connections)
        {
            _ensuredDatabaseKeys.TryRemove(connection, out _);
            foreach (var schema in _ensuredSchemaKeys.Keys.Where(key => key.StartsWith($"{connection}|", StringComparison.Ordinal)))
            {
                _ensuredSchemaKeys.TryRemove(schema, out _);
            }
            eventSequenceMigrator.ClearMigrationCache(connection);
            uniqueConstraintMigrator.ClearMigrationCache(connection);
            ClearNamespacePool(connection);
        }

        void EvictOptions<TContext>(ConcurrentDictionary<string, CachedDbContextOptions<TContext>> cache)
            where TContext : DbContext
        {
            foreach (var entry in cache)
            {
                if (TargetsDropDatabase(entry.Value.ConnectionString, target) && cache.TryRemove(entry)) connections.Add(entry.Value.ConnectionString);
            }
        }
    }

    sealed record NamespaceDropTarget(string Name, SqlDatabaseCatalog? Catalog, string[] Connections);
}
