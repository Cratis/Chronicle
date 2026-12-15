// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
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
        var identity = DatabaseIdentity.ForNamespace(store, removal);
        var logger = serviceProvider.GetService<ILogger<Database>>() ?? NullLogger<Database>.Instance;
        if (!BranchScope.EventStoreSuffixOf(removal.Namespace).IsNone)
        {
            // A branch owns its suffixed tables, never its origin's database. A rehearsal owns its database.
            await DropScopeTables(store, removal.Namespace, identity, removal.StorageName is null ? null : StillRemoving);
            return;
        }

        var target = await FindDropTarget(identity, logger);
        if (target is null) return;

        var (connections, locks) = await LockNamespaceCaches(target);
        try
        {
            EvictNamespaceDropCaches(target, connections, locks);
            await DropOwnedTarget(identity, target, StillRemoving);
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
            if (NamespaceRemovalStages.IsIssuingDrop(current, removal)) return true;

            NamespaceDropSkipped(logger, identity.LogicalName(string.Empty));
            return false;
        }
    }

    /// <summary>Forgets this node's cached state for a namespace database, without deleting any data.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The exact namespace name.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>Covers every namespace database Chronicle named, with or without creation proof, because the proof is cleared once a drop succeeds; the permanent name binding is kept.</remarks>
    internal async Task ForgetNamespace(EventStoreName store, EventStoreNamespaceName @namespace)
    {
        if (!BranchScope.EventStoreSuffixOf(@namespace).IsNone)
        {
            // The database binding is the origin's; a branch has nothing of its own to forget.
            return;
        }

        var identity = await CurrentNamespaceIdentity(store, @namespace);
        var target = await FindDropTarget(identity, requireCreationProof: false);
        if (target is not null)
        {
            var (connections, locks) = await LockNamespaceCaches(target);
            try
            {
                EvictNamespaceDropCaches(target, connections, locks);
            }
            finally
            {
                foreach (var migrationLock in locks) migrationLock.Semaphore.Release();
            }
        }
        _databaseNames.Forget(identity);
    }

    /// <summary>Checks for an exact Chronicle-owned database without provisioning or migrating it.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The exact namespace name.</param>
    /// <returns>Whether the namespace's own database exists.</returns>
    internal async Task<bool> NamespaceDatabaseExists(EventStoreName store, EventStoreNamespaceName @namespace) =>
        await NamespaceDatabaseExists(@namespace, await CurrentNamespaceIdentity(store, @namespace));

    /// <summary>Checks the location pinned by a removal checkpoint without opening the current namespace.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="removal">The pinned removal checkpoint.</param>
    /// <returns>Whether the checkpoint's own database or tables remain.</returns>
    internal Task<bool> NamespaceDatabaseExists(EventStoreName store, NamespaceLifecycle removal) =>
        NamespaceDatabaseExists(removal.Namespace, DatabaseIdentity.ForNamespace(store, removal));

    /// <summary>Gets the physical database name of a namespace, optionally requiring that it can be removed safely.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The exact namespace name.</param>
    /// <param name="requireRemovable">Whether to refuse a database which cannot be removed safely.</param>
    /// <returns>The physical database name, or null if there is none.</returns>
    /// <exception cref="InvalidOperationException">Thrown when removal is required but the database is platform-owned or cannot be safely removed.</exception>
    internal async Task<string?> GetNamespaceDatabaseName(EventStoreName store, EventStoreNamespaceName @namespace, bool requireRemovable)
    {
        var identity = new DatabaseIdentity(DatabaseKind.Namespace, store.Value, BranchScope.EventStoreNamespaceOf(@namespace).Value);
        if (requireRemovable && (SqlConnectionStrings.OwnsPlacement(await _resolution.Resolve(identity, ConnectionPurpose.Runtime)) ||
            SqlConnectionStrings.OwnsPlacement(await _resolution.Resolve(identity, ConnectionPurpose.Schema))))
        {
            throw new InvalidOperationException($"Namespace '{@namespace}' uses platform-owned placement and cannot be physically discarded.");
        }

        var connection = UsesBindings ? await KnownDropConnection(identity) : ConnectionStringFor(identity.LogicalName(string.Empty));
        if (connection is null)
        {
            return null;
        }

        var name = PhysicalDropName(connection);
        if (requireRemovable && await FindDropTarget(identity) is null)
        {
            var catalog = UsesBindings ? new SqlDatabaseCatalog(options.Value.Storage.ConnectionDetails, _resolution.PrepareRawConnection) : null;
            if (string.IsNullOrEmpty(name) || (catalog is { } ? await catalog.ExistsExactly(name) : SqliteFiles(name).Any()))
            {
                throw new InvalidOperationException($"Namespace '{@namespace}' has a database that cannot be safely removed.");
            }
        }

        return name;
    }

    /// <summary>Verifies that the rehearsal database matches its exclusive SQL database name binding.</summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The exact namespace name.</param>
    /// <param name="databaseName">The physical database name to verify.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidOperationException">Thrown when ownership cannot be verified or the binding does not match.</exception>
    internal async Task VerifyRehearsalDatabaseOwnership(EventStoreName store, EventStoreNamespaceName @namespace, string? databaseName)
    {
        // A resolver or a named sink can bypass the cluster-wide unique DatabaseNames bindings.
        if (!UsesBindings || _resolution.IsConfigured || options.Value.Sinks.Configurations.Count != 0)
        {
            throw new InvalidOperationException("Exclusive rehearsal database ownership requires SQL database name bindings without custom connection resolution or named sinks.");
        }

        var identity = new DatabaseIdentity(DatabaseKind.Namespace, store.Value, @namespace.Value);
        await using var cluster = await OpenUnmigratedClusterAsync(ConnectionPurpose.Schema);
        var binding = await cluster.DatabaseNames.AsNoTracking().SingleOrDefaultAsync(row =>
            row.Kind == identity.Kind && row.EventStore == identity.EventStore && row.Namespace == identity.Namespace);
        if (binding is null || binding.Identity != identity || !string.Equals(binding.PhysicalName, databaseName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The rehearsal database does not match its exclusive SQL database name binding.");
        }
    }

    static Task<bool> DropTargetExists(NamespaceDropTarget target) => target.Catalog is { } catalog
        ? catalog.ExistsExactly(target.Name)
        : Task.FromResult(SqliteFiles(target.Name).Any());

    static bool HasUnsafeSqliteIdentity(DatabaseIdentity identity) => HasUnsafeFileName(identity.EventStore) || HasUnsafeFileName(identity.Namespace) ||
        identity.StorageName?.IndexOfAny(['+', '/', '\\', '?', '%', ':']) >= 0;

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
            return new[] { path, $"{path}-wal", $"{path}-shm", $"{path}-journal" }
                .Where(file => existing.Contains(Path.GetFileName(file)) && (file == path || !HasSqliteDatabaseHeader(file)));
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }

    static bool HasSqliteDatabaseHeader(string path)
    {
        var signature = "SQLite format 3\0"u8;
        Span<byte> header = stackalloc byte[signature.Length];
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length && header.SequenceEqual(signature);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    static async Task CheckpointSqlite(NamespaceDropTarget target, Func<Task<bool>> stillRemoving)
    {
        // Opening or closing SQLite may itself modify sidecars. Do not open when a sidecar path is a primary database.
        var path = target.Name;
        if (!SqliteFiles(path).Contains(path, StringComparer.Ordinal) ||
            new[] { $"{path}-wal", $"{path}-shm", $"{path}-journal" }.Any(HasSqliteDatabaseHeader))
        {
            return;
        }
        var builder = new SqliteConnectionStringBuilder(target.SchemaConnection) { Mode = SqliteOpenMode.ReadWrite, Pooling = false };
        await using var connection = new SqliteConnection(builder.ConnectionString);
        if (!await stillRemoving()) return;
        await connection.OpenAsync();
        await using var checkpoint = connection.CreateCommand();
        checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        if (await stillRemoving()) await checkpoint.ExecuteNonQueryAsync();
    }

    static async Task DeleteSqliteFiles(string path, Func<Task<bool>> stillRemoving)
    {
        foreach (var file in SqliteFiles(path))
        {
            if (!await stillRemoving()) return;

            // Check the header again after the async lifecycle read.
            if (file == path || !HasSqliteDatabaseHeader(file)) File.Delete(file);
        }
    }

    static async Task DropSqliteNamespace(NamespaceDropTarget target, Func<Task<bool>> stillRemoving)
    {
        var path = target.Name;
        try
        {
            await CheckpointSqlite(target, stillRemoving);
        }
        catch (SqliteException error)
        {
            throw new NamespaceDatabaseCouldNotBeDropped(DatabaseType.Sqlite, Path.GetFileName(path), error);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await DeleteSqliteFiles(path, stillRemoving);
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

    async Task DropOwnedTarget(DatabaseIdentity identity, NamespaceDropTarget target, Func<Task<bool>> stillRemoving)
    {
        if (target.Catalog is { } catalog)
        {
            await catalog.Drop(target.Name, stillRemoving);
        }
        else
        {
            await DropSqliteNamespace(target, stillRemoving);
        }

        if (!await DropTargetExists(target)) await ClearNamespaceCreationProof(identity, target.CreationId, stillRemoving);
    }

    async Task<bool> NamespaceDatabaseExists(EventStoreNamespaceName name, DatabaseIdentity identity)
    {
        if (!BranchScope.EventStoreSuffixOf(name).IsNone)
        {
            return await ScopeTablesExist(name, identity);
        }

        var target = await FindDropTarget(identity);
        return target is not null && await DropTargetExists(target);
    }

    async Task<NamespaceDropTarget?> FindDropTarget(DatabaseIdentity identity, ILogger? logger = null, bool requireCreationProof = true)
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
        var creationId = Guid.Empty;
        if (requireCreationProof)
        {
            if (await NamespaceCreationProof(identity, name) is not { } proof) return Retain("no proof of Chronicle creation");
            creationId = proof;
        }

        return new(
            name,
            catalog,
            TargetFor(identity, ConnectionPurpose.Runtime, connection, runtime).ConnectionString,
            TargetFor(identity, ConnectionPurpose.Schema, connection, schema).ConnectionString,
            creationId);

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
        var combined = $"{identity.EventStore}+{identity.BindingNamespace}";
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

    async Task<(HashSet<string> Connections, DatabaseMigrationLock[] Locks)> LockNamespaceCaches(NamespaceDropTarget target)
    {
        var connections = new HashSet<string>([target.RuntimeConnection, target.SchemaConnection], StringComparer.Ordinal);
        foreach (var connection in _ensuredDatabaseKeys.Keys)
        {
            if (TargetsDropDatabase(connection, target)) connections.Add(connection);
        }
        var locks = connections.Order(StringComparer.Ordinal).Select(DatabaseMigrationLock.For).Distinct().ToArray();
        foreach (var migrationLock in locks) await migrationLock.Semaphore.WaitAsync();
        return (connections, locks);
    }

    sealed record NamespaceDropTarget(string Name, SqlDatabaseCatalog? Catalog, string RuntimeConnection, string SchemaConnection, Guid CreationId);
}
