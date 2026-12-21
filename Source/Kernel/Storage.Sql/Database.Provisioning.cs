// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Sql.Branches;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>
/// The part of <see cref="Database"/> that creates databases and schemas and keeps their tables migrated.
/// </content>
public partial class Database
{
    static async Task Execute(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The only interpolated value is the configured schema name, quoted as an identifier.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    static async Task<long> Scalar(System.Data.Common.DbConnection connection, string sql, string schema, CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Constant SQL; the schema is a parameter.
        command.CommandText = sql;
#pragma warning restore CA2100
        var parameter = command.CreateParameter();
        parameter.ParameterName = "schema";
        parameter.Value = schema;
        command.Parameters.Add(parameter);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    Task EnsureMigratedOnce(string key, SqlTarget target, DbContext context) => MigrateWithLock(context, target, key);

    void RefreshMigrationCaches(DatabaseMigrationLock migrationLock)
    {
        if (_migrationGenerations.GetValueOrDefault(migrationLock) == migrationLock.Generation)
        {
            return;
        }

        // Another Database instance may have reset this file. Its local cache clear cannot invalidate ours.
        ClearTableMigrationCache(string.Empty);
        _migrationGenerations[migrationLock] = migrationLock.Generation;
    }

    /// <summary>
    /// Serializes EF Core <c language="csharp">MigrateAsync</c> calls per physical target to prevent concurrent migration race conditions
    /// when multiple grains — or multiple kernel processes, through <see cref="DatabaseSchemaLock"/> — access the same database simultaneously.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/> to migrate.</param>
    /// <param name="target">The <see cref="SqlTarget"/> the context connects to.</param>
    /// <param name="key">The migration cache key for this context.</param>
    /// <param name="cancellationToken">Cancels provisioning, lock waits, migration, or verification.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="DatabaseMigrationIncomplete">A duplicate object left migrations pending.</exception>
    async Task MigrateWithLock(DbContext context, SqlTarget target, string key, CancellationToken cancellationToken = default)
    {
        // SQLite normally creates the file on first open. For derived namespace targets we
        // claim the file explicitly to distinguish creation from adoption. PostgreSQL and SQL Server require the database to
        // exist before a connection succeeds, so explicitly create it first when the
        // event-store / namespace targets a per-database isolation name that has not
        // been provisioned yet. This mirrors MongoDB, where each event store and each
        // namespace lives in its own database that the kernel creates on first access.
        var migrationLock = DatabaseMigrationLock.For(target.ConnectionString);
        var cacheKey = (migrationLock, key);
        if (VerifySchema)
        {
            if (_migratedKeys.TryGetValue(cacheKey, out var verified) && verified == migrationLock.Generation)
            {
                return;
            }

            // The release-ordered migrator verifies instead of migrating; only a passing check is cached.
            await EnsureDatabaseExists(context, target, cancellationToken);
            await context.Database.MigrateAsync(cancellationToken);
            _migratedKeys[cacheKey] = migrationLock.Generation;
            return;
        }

        await EnsureDatabaseExists(context, target, cancellationToken);
        if (_migratedKeys.TryGetValue(cacheKey, out var generation) && generation == migrationLock.Generation)
        {
            return;
        }

        await migrationLock.Semaphore.WaitAsync(cancellationToken);
        try
        {
            RefreshMigrationCaches(migrationLock);
            if (_migratedKeys.TryGetValue(cacheKey, out generation) && generation == migrationLock.Generation)
            {
                return;
            }

            try
            {
                // EF Core takes its own migrations lock in the database as well; this one also covers the history
                // table it creates before taking that lock, and keeps all of Chronicle's schema changes in one queue.
                await DatabaseSchemaLock.RunAfterProvisioning(context, () => context.Database.MigrateAsync(cancellationToken), Telemetry, cancellationToken);
            }
            catch (Exception ex) when (IsAlreadyExistsException(ex))
            {
                var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).FirstOrDefault();
                if (pending is not null)
                {
                    throw new DatabaseMigrationIncomplete(context.Database.GetDbConnection().Database, pending, ex);
                }

                // Only a complete migration history proves the concurrent migration succeeded.
            }

            await ReportIdentifiersAwaitingReview(context, target, cancellationToken);
            _migratedKeys[cacheKey] = migrationLock.Generation;
        }
        finally
        {
            migrationLock.Semaphore.Release();
        }
    }

    /// <summary>
    /// Make sure the database and schema a context connects to exist.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/>.</param>
    /// <param name="target">The <see cref="SqlTarget"/> it connects to.</param>
    /// <param name="cancellationToken">Cancels database and schema provisioning or verification.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="DatabaseDoesNotExist">The database is missing and storage may not create it.</exception>
    async Task EnsureDatabaseExists(DbContext context, SqlTarget target, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (VerifySchema)
        {
            await VerifyDatabase(context, target, cancellationToken);
            return;
        }

        var connectionString = target.ConnectionString;
        var databaseType = connectionString.GetDatabaseType();
        if (databaseType == DatabaseType.Sqlite)
        {
            await EnsureDerivedSqliteNamespace(target, cancellationToken);
            return;
        }

        if (databaseType is not DatabaseType.PostgreSql and not DatabaseType.SqlServer) return;

        // Hot-path fast-skip: once a database has been confirmed to exist for this connection
        // string we never roundtrip again. The kernel calls EnsureDatabaseExists on every read
        // model / table request, so without this cache PostgreSQL/SQL Server would issue an
        // ExistsAsync probe per operation — a cumulative slowdown that visibly dominates the
        // ResetKernelState window on integration test boundaries.
        if (!_ensuredDatabaseKeys.ContainsKey(connectionString))
        {
            await CreateDatabaseIfMissing(context, target, databaseType, cancellationToken);
        }

        // The database may have just been created here or by a peer, so give its first open the same 4060 grace as the
        // schema lock. Otherwise a configured schema fails startup while the new database is still coming online.
        await EnsureSchema(context, target, databaseType, missingDatabaseGrace: SqlConnectionOpenRetry.ProvisionedDatabaseGrace, cancellationToken: cancellationToken);
    }

    async Task CreateDatabaseIfMissing(DbContext context, SqlTarget target, DatabaseType databaseType, CancellationToken cancellationToken = default)
    {
        var connectionString = target.ConnectionString;
        var migrationLock = DatabaseMigrationLock.For(connectionString).Semaphore;
        await migrationLock.WaitAsync(cancellationToken);
        try
        {
            if (_ensuredDatabaseKeys.ContainsKey(connectionString))
            {
                return;
            }

            if (databaseType == DatabaseType.SqlServer && CanCreateSchema)
            {
                // Lock in master before probing the target. A peer must not open the new database while
                // EF is still enabling READ_COMMITTED_SNAPSHOT, which needs exclusive database access.
                await SqlServerDatabaseCreation.RunWithLock(
                    connectionString,
                    _resolution.PrepareRawConnection,
                    holdsLock => CreateDatabase(context, target, databaseType, holdsLock, cancellationToken),
                    cancellationToken);
            }
            else
            {
                await CreateDatabase(context, target, databaseType, false, cancellationToken);
            }

            _ensuredDatabaseKeys.TryAdd(connectionString, true);
        }
        finally
        {
            migrationLock.Release();
        }
    }

    async Task CreateDatabase(DbContext context, SqlTarget target, DatabaseType databaseType, bool holdsLock, CancellationToken cancellationToken)
    {
        var creator = context.Database.GetInfrastructure().GetRequiredService<IRelationalDatabaseCreator>();
        if (await creator.ExistsAsync(cancellationToken))
        {
            if (databaseType == DatabaseType.SqlServer && holdsLock)
            {
                // Never evict sessions from an existing database, even if a prior start left it apparently empty.
                await SqlServerReadCommittedSnapshot.WarnIfOff(target.ConnectionString, _resolution.PrepareRawConnection, _readCommittedSnapshotLogger.Value, cancellationToken);
            }
        }
        else
        {
            if (!CanCreateSchema)
            {
                throw new DatabaseDoesNotExist(context.Database.GetDbConnection().Database);
            }

            var connectionToTarget = context.Database.GetDbConnection();
            var created = databaseType == DatabaseType.SqlServer
                ? await CreateSqlServerDatabase(creator, target, connectionToTarget.Database, cancellationToken)
                : await CreatePostgreSqlDatabase(creator, target, cancellationToken);

            if (connectionToTarget is SqlConnection connection)
            {
                // ExistsAsync's failed login to the missing database is cached by the pool. The losing
                // CreateAsync exits before EF clears that pool, so MigrateAsync would see the cached 4060
                // and try CREATE DATABASE again even though the schema-lock connection can already open it.
                SqlConnection.ClearPool(connection);
            }

            if (created && target.DerivedNamespace is { } identity)
            {
                await RecordNamespaceCreation(identity, PhysicalDropName(target.ConnectionString), cancellationToken);
            }
        }
    }

    async Task<bool> CreateSqlServerDatabase(IRelationalDatabaseCreator creator, SqlTarget target, string name, CancellationToken cancellationToken)
    {
        if (await UsesHandWrittenCreation(target, name, cancellationToken))
        {
            // Used for long names and to bound waits for sessions holding a new database while enabling RCSI.
            return await SqlServerDatabaseCreation.Create(target.ConnectionString, _readCommittedSnapshotLogger.Value, _resolution.PrepareRawConnection, cancellationToken);
        }

        // Retain EF's Azure readiness retry and the master-unavailable fallback. Do not catch duplicates
        // around EF's combined operation: the fallback may include ALTER, whose failures must escape.
        await creator.CreateAsync(cancellationToken);
        return true;
    }

    async Task<bool> CreatePostgreSqlDatabase(IRelationalDatabaseCreator creator, SqlTarget target, CancellationToken cancellationToken)
    {
        if (target.DerivedNamespace is not null)
        {
            // Npgsql's EF creator can return successfully after losing a concurrent CREATE DATABASE race.
            var catalog = new SqlDatabaseCatalog(target.ConnectionString, _resolution.PrepareRawConnection);
            return await catalog.CreatePostgreSql(catalog.ClusterName, cancellationToken);
        }

        try
        {
            await creator.CreateAsync(cancellationToken);
        }
        catch (Exception ex) when (IsAlreadyExistsException(ex))
        {
            // Preserve the existing duplicate handling for databases that don't need proof.
        }

        return false;
    }

    async Task<bool> UsesHandWrittenCreation(SqlTarget target, string database, CancellationToken cancellationToken)
    {
        if (database.Length > 124)
        {
            return true;
        }

        var builder = new SqlConnectionStringBuilder(target.ConnectionString) { Pooling = false, InitialCatalog = "master" };
        await using var connection = new SqlConnection(builder.ConnectionString);
        try
        {
            await _resolution.PrepareRawConnection(connection);
            await SqlConnectionOpenRetry.Open(connection, cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('EngineEdition'))";
            return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) != SqlServerReadCommittedSnapshot.AzureSqlDatabaseEdition;
        }
        catch (SqlException)
        {
            // An identity that cannot use master keeps EF's creation, which is what it did before.
            return false;
        }
    }

    /// <summary>
    /// Make sure the schema a context keeps its tables in exists, and that the database user lands in it.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/>.</param>
    /// <param name="target">The <see cref="SqlTarget"/> it connects to.</param>
    /// <param name="databaseType">The <see cref="DatabaseType"/>.</param>
    /// <param name="verify">Whether schema creation must be refused.</param>
    /// <param name="missingDatabaseGrace">How long the open treats SQL Server error 4060 as a database still coming online.</param>
    /// <param name="cancellationToken">Cancels opening the connection or ensuring the schema.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SchemaDoesNotExist">The schema is missing and storage may not create it.</exception>
    /// <exception cref="DefaultSchemaMismatch">The SQL Server user does not have the schema as its default schema.</exception>
    async Task EnsureSchema(DbContext context, SqlTarget target, DatabaseType databaseType, bool verify = false, TimeSpan missingDatabaseGrace = default, CancellationToken cancellationToken = default)
    {
        var key = $"{target.ConnectionString}|{target.Schema}";
        if (string.IsNullOrEmpty(target.Schema) || _ensuredSchemaKeys.ContainsKey(key))
        {
            return;
        }

        var database = context.Database.GetDbConnection().Database;
        var connection = context.Database.GetDbConnection();
        await SqlConnectionOpenRetry.Open(context.Database, missingDatabaseGrace, cancellationToken: cancellationToken);
        try
        {
            if (databaseType == DatabaseType.PostgreSql)
            {
                await EnsurePostgreSqlSchema(connection, database, target.Schema, verify, cancellationToken);
            }
            else
            {
                await EnsureSqlServerSchema(connection, database, target.Schema, verify, cancellationToken);
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        _ensuredSchemaKeys.TryAdd(key, true);
    }

    async Task EnsurePostgreSqlSchema(System.Data.Common.DbConnection connection, string database, string schema, bool verify, CancellationToken cancellationToken = default)
    {
        if (CanCreateSchema && !verify)
        {
            try
            {
                await Execute(connection, $"CREATE SCHEMA IF NOT EXISTS \"{schema.Replace("\"", "\"\"", StringComparison.Ordinal)}\"", cancellationToken);
            }
            catch (Exception ex) when (IsAlreadyExistsException(ex))
            {
                // Two concurrent IF NOT EXISTS creations can still collide on the catalog; the schema is there.
            }

            return;
        }

        if (await Scalar(connection, "SELECT COUNT(*) FROM pg_namespace WHERE nspname = @schema", schema, cancellationToken) == 0)
        {
            throw new SchemaDoesNotExist(database, schema);
        }
    }

    async Task EnsureSqlServerSchema(System.Data.Common.DbConnection connection, string database, string schema, bool verify, CancellationToken cancellationToken = default)
    {
        if (await Scalar(connection, "SELECT COUNT(*) FROM sys.schemas WHERE name = @schema", schema, cancellationToken) == 0)
        {
            if (!CanCreateSchema || verify)
            {
                throw new SchemaDoesNotExist(database, schema);
            }

            try
            {
                await Execute(connection, $"CREATE SCHEMA [{schema.Replace("]", "]]", StringComparison.Ordinal)}]", cancellationToken);
            }
            catch (Exception ex) when (IsAlreadyExistsException(ex))
            {
                // Another kernel created the schema between the check and the creation (SQL Server 2714).
            }
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT SCHEMA_NAME()";
        var actual = Convert.ToString(await command.ExecuteScalarAsync(cancellationToken)) ?? string.Empty;
        if (!string.Equals(actual, schema, StringComparison.OrdinalIgnoreCase))
        {
            throw new DefaultSchemaMismatch(database, schema, actual);
        }
    }

    async Task EnsureTableMigrated<TDbContext>(TDbContext context, SqlTarget target)
        where TDbContext : DbContext, ITableDbContext
    {
        if (target.ConnectionString.GetDatabaseType() != DatabaseType.Sqlite)
        {
            await context.EnsureTableExists();
            return;
        }

        var migrationLock = DatabaseMigrationLock.For(target.ConnectionString);

        // Replay can rename or drop read-model tables without a reset. Always let their
        // migrator check existence; only stable table contexts may use the generation cache.
        var cacheTable = context is not ReadModelDbContext;
        var key = (migrationLock, typeof(TDbContext), context.TableName);
        if (cacheTable && _ensuredTableGenerations.TryGetValue(key, out var generation) && generation == migrationLock.Generation)
        {
            return;
        }

        await migrationLock.Semaphore.WaitAsync();
        try
        {
            RefreshMigrationCaches(migrationLock);
            if (cacheTable && _ensuredTableGenerations.TryGetValue(key, out generation) && generation == migrationLock.Generation)
            {
                return;
            }

            await context.EnsureTableExists();
            if (cacheTable)
            {
                _ensuredTableGenerations[key] = migrationLock.Generation;
            }
        }
        finally
        {
            migrationLock.Semaphore.Release();
        }
    }

    async Task<DbContextScope<TDbContext>> GetOrCreateTableDbContext<TDbContext>(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        string tableName,
        ConcurrentDictionary<string, CachedDbContextOptions<TDbContext>> optionsCache,
        Func<DbContextOptions<TDbContext>, string, TDbContext> createDbContext)
        where TDbContext : DbContext, ITableDbContext
    {
        // A branch keeps its tables in its origin's event store database, named with its suffix.
        var suffix = BranchScope.EventStoreSuffixOf(@namespace);

        // DbContext ownership transfers to DbContextScope, which disposes it.
#pragma warning disable CA2000
        var dbContext = await CreateContext(
            await CurrentNamespaceIdentity(eventStore, @namespace),
            $"{eventStore.Value}:{@namespace.Value}:{tableName}",
            optionsCache,
            options => createDbContext(options, TableSuffixes.Name(suffix, tableName, TableSuffixes.ProviderOf(options))),
            async (context, target) =>
            {
                // Every event store / namespace pair lives in its own database, and PostgreSQL / SQL Server
                // refuse a connection to one that does not exist yet. Namespace() creates it on the way past,
                // but nothing guarantees it ran first: appending to a namespace reaches its event-sequence
                // table through here, so a namespace whose Namespaces table was never touched arrives at a
                // database that is not there. Provision it the same way GetOrCreateReadModelDbContext does.
                await EnsureDatabaseExists(context, target);

                // SQLite skips already-ensured tables in the current reset generation without
                // taking the file lock; other providers retain their table migrator's own cache.
                await EnsureTableMigrated(context, target);
            },
            suffix: suffix);
#pragma warning restore CA2000

        return new DbContextScope<TDbContext>(dbContext, static () => { });
    }

    async Task<DbContextScope<ReadModelDbContext>> GetOrCreateReadModelDbContext(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        string tableName,
        Func<DbContextOptions<ReadModelDbContext>, string, ReadModelDbContext> createDbContext,
        ConnectionPurpose purpose,
        Sinks.SinkProvenanceTarget? admittedTarget)
    {
#pragma warning disable CA2000
        var dbContext = await CreateContext(
            new(DatabaseKind.ReadModels, eventStore.Value, @namespace.Value),
            $"readmodel:{eventStore.Value}:{@namespace.Value}:{tableName}",
            _readModelOptions,
            options => createDbContext(options, tableName),
            async (context, target) =>
            {
                // Read models live in their own database (one per event store / non-default namespace
                // pair), matching the MongoDB layout. PostgreSQL / SQL Server require the database to
                // exist before any connection succeeds; SQLite creates the file on first connection.
                await EnsureDatabaseExists(context, target);
                await EnsureTableMigrated(context, target);
            },
            purpose,
            context => admittedTarget?.Ensure(context));
#pragma warning restore CA2000

        return new DbContextScope<ReadModelDbContext>(dbContext, static () => { });
    }
}
