// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceMigrator
{
    static readonly ConcurrentDictionary<(string Server, string Database, string? SearchPath, string Index), byte> _scheduledCorrelationIndexes = new();

    /// <summary>
    /// Gets a correlation index name that fits PostgreSQL's identifier limit.
    /// </summary>
    /// <param name="tableName">The event sequence table.</param>
    /// <returns>The index name.</returns>
    internal static string CorrelationIndexName(string tableName)
    {
        var name = $"IX_{tableName}_correlationId";
        if (Encoding.UTF8.GetByteCount(name) <= 63) return name;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(tableName)))[..16];
        return $"IX_{hash}_correlationId";
    }

    /// <summary>
    /// Queues the optional index, and the drop of legacy prefix indexes, on a connection independent of the caller's scoped context.
    /// </summary>
    /// <param name="context">The already migrated sequence context.</param>
    /// <param name="logger">The optional-index logger.</param>
    /// <param name="stopping">The application stopping token.</param>
    /// <returns>The background attempt; runtime callers do not wait for it.</returns>
    internal static Task QueueCorrelationIndex(EventSequenceDbContext context, ILogger<EventSequenceMigrator> logger, CancellationToken stopping)
    {
        var tableName = context.TableName;
        var attempt = Task.CompletedTask;
        try
        {
            var correlation = SupportsCorrelationIndex(context) && ClaimIndex(context, CorrelationIndexName(tableName));
            var eventSource = context.Database.IsNpgsql() && ClaimIndex(context, RedundantEventSourceIndexName(tableName));
            var tags = context.Database.IsNpgsql() && ClaimIndex(context, RedundantTagsIndexName);
            if (correlation || eventSource || tags)
            {
                var create = context.IndependentContextFactory();

                // Do not carry a grain's execution context or ambient transaction into the worker.
                using var flow = ExecutionContext.SuppressFlow();
                attempt = Task.Run(() => BuildIndexesInBackground(create, tableName, correlation, eventSource, tags, logger, stopping), CancellationToken.None);
            }
        }
        catch (Exception exception)
        {
            logger.CorrelationIndexUnavailable(exception, tableName);
        }

        return attempt;
    }

    /// <summary>
    /// Attempts the optional index and reports whether it is ready.
    /// </summary>
    /// <param name="context">The already migrated sequence context.</param>
    /// <param name="offline">Whether to wait for another PostgreSQL builder or permit a build on a populated SQLite table.</param>
    /// <param name="logger">The optional-index logger.</param>
    /// <param name="cancellationToken">Cancellation of provisioning or application shutdown.</param>
    /// <returns>Whether the index is ready or unsupported by the current provider.</returns>
    internal static async Task<bool> EnsureCorrelationIndex(EventSequenceDbContext context, bool offline, ILogger<EventSequenceMigrator> logger, CancellationToken cancellationToken)
    {
        if (!SupportsCorrelationIndex(context))
        {
            return true;
        }

        try
        {
            await context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                if (context.Database.IsNpgsql())
                {
                    await EnsurePostgreSqlCorrelationIndex(context, offline, cancellationToken);
                    return true;
                }

                if (context.Database.IsSqlServer())
                {
                    var built = await EnsureSqlServerCorrelationIndex(context, offline, cancellationToken);
                    if (!built)
                    {
                        logger.SqlServerCorrelationIndexPending(context.TableName, CorrelationIndexName(context.TableName));
                    }

                    return built;
                }

                var ready = await EnsureSqliteCorrelationIndex(context, offline, cancellationToken);
                if (!ready)
                {
                    logger.CorrelationIndexPending(context.TableName, CorrelationIndexName(context.TableName));
                }

                return ready;
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.CorrelationIndexUnavailable(exception, context.TableName);
            return false;
        }
    }

    static bool ClaimIndex(EventSequenceDbContext context, string indexName)
    {
        var connection = context.Database.GetDbConnection();
        var searchPath = context.Database.IsNpgsql() ? new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString()).SearchPath : SqlServerSchemaScope(context);
        return _scheduledCorrelationIndexes.TryAdd((connection.DataSource, connection.Database, searchPath, indexName), 0);
    }

    /// <summary>
    /// SQL Server keeps tables in the default schema of the database user, so the login tells the schemas of one database apart.
    /// </summary>
    /// <param name="context">The context to scope.</param>
    /// <returns>The scope, or null when the context is not SQL Server.</returns>
    static string? SqlServerSchemaScope(EventSequenceDbContext context) =>
        context.Database.IsSqlServer() && context.Database.GetConnectionString() is { } connectionString
            ? $"user:{new SqlConnectionStringBuilder(connectionString).UserID}"
            : null;

    static bool SupportsCorrelationIndex(EventSequenceDbContext context)
    {
        return context.Database.IsNpgsql() || context.Database.IsSqlite() || context.Database.IsSqlServer();
    }

#pragma warning disable CA2100 // Catalog values are parameters; DDL identifiers are delimited by the provider.
    static async Task EnsurePostgreSqlCorrelationIndex(EventSequenceDbContext context, bool offline, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var sql = context.GetService<ISqlGenerationHelper>();
        var tableName = context.TableName;
        var indexName = CorrelationIndexName(tableName);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 0;
        command.CommandText = "SELECT current_schema()";
        if (await command.ExecuteScalarAsync(cancellationToken) is not string schema)
        {
            throw new InvalidOperationException("No current schema is available for the correlation index.");
        }

        // A concurrent build is marked invalid while in progress. Keep other kernels from treating it as abandoned
        // without holding the database-wide schema lock during the build.
        var schemaLock = PostgreSqlDatabaseSchemaLock.Instance;
        var resource = $"Cratis.Chronicle.CorrelationIndex:{schema}:{indexName}";
        if (offline)
        {
            command.CommandText = "SELECT pg_advisory_lock(@key)";
            var key = command.CreateParameter();
            key.ParameterName = "key";
            key.Value = PostgreSqlDatabaseSchemaLock.KeyFor(resource);
            command.Parameters.Add(key);
            await command.ExecuteScalarAsync(cancellationToken);
            command.Parameters.Clear();
        }
        else
        {
            await schemaLock.Acquire(connection, resource, TimeSpan.Zero, cancellationToken);
        }

        try
        {
            command.CommandText = "SELECT i.indisvalid FROM pg_index i " +
                "JOIN pg_class ix ON ix.oid = i.indexrelid " +
                "JOIN pg_namespace n ON n.oid = ix.relnamespace " +
                "WHERE n.nspname = @schema AND ix.relname = @index";
            command.AddName("schema", schema);
            command.AddName("index", indexName);
            var valid = await command.ExecuteScalarAsync(cancellationToken);
            if (valid is true)
            {
                return;
            }

            command.Parameters.Clear();
            if (valid is false)
            {
                command.CommandText = $"DROP INDEX CONCURRENTLY IF EXISTS {sql.DelimitIdentifier(indexName, schema)}";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            command.CommandText = $"CREATE INDEX CONCURRENTLY IF NOT EXISTS {sql.DelimitIdentifier(indexName)} ON {sql.DelimitIdentifier(tableName, schema)} ({sql.DelimitIdentifier(nameof(EventEntry.CorrelationId))})";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            await schemaLock.Release(connection, resource);
        }
    }

    static async Task<bool> EnsureSqliteCorrelationIndex(EventSequenceDbContext context, bool offline, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var sql = context.GetService<ISqlGenerationHelper>();
        var tableName = context.TableName;
        var indexName = CorrelationIndexName(tableName);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 0;

        // SQLite can interpret a quoted missing column as a string literal, creating an expression index instead.
        command.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'index' AND tbl_name = @table AND name = @index) THEN 1 " +
            "WHEN EXISTS (SELECT 1 FROM pragma_table_xinfo(@table) WHERE name = @column) THEN 0 ELSE -1 END";
        command.AddName("table", tableName);
        command.AddName("column", nameof(EventEntry.CorrelationId));
        command.AddName("index", indexName);
        var state = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        if (state == 1)
        {
            return true;
        }

        if (state == -1)
        {
            throw new InvalidOperationException("The sequence table has no correlation ID column to index.");
        }

        command.Parameters.Clear();
        var table = sql.DelimitIdentifier(tableName);
        var createIndex = $"CREATE INDEX IF NOT EXISTS {sql.DelimitIdentifier(indexName)} ON {table} ({sql.DelimitIdentifier(nameof(EventEntry.CorrelationId))})";
        if (!offline)
        {
            return await IndexEmptySqliteTable(command, table, createIndex, cancellationToken);
        }

        command.CommandText = createIndex;
        await command.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }

    static async Task<bool> IndexEmptySqliteTable(DbCommand command, string table, string createIndex, CancellationToken cancellationToken)
    {
        command.CommandText = $"SELECT NOT EXISTS (SELECT 1 FROM {table})";
        if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
        {
            return false;
        }

        // SQLite uses BEGIN IMMEDIATE for Serializable. Recheck under the writer lock before building.
        await using var transaction = await command.Connection!.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        command.Transaction = transaction;
        if (!Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken)))
        {
            return false;
        }

        command.CommandText = createIndex;
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
#pragma warning restore CA2100

    static async Task BuildIndexesInBackground(Func<EventSequenceDbContext> create, string tableName, bool correlation, bool eventSource, bool tags, ILogger<EventSequenceMigrator> logger, CancellationToken stopping)
    {
        try
        {
            stopping.ThrowIfCancellationRequested();
            await using var worker = create();
            if (correlation)
            {
                await EnsureCorrelationIndex(worker, offline: false, logger, stopping);
            }

            // After the build: both PostgreSQL statements are CONCURRENTLY on one table and must not overlap.
            await DropRedundantPrefixIndexes(worker, eventSource, tags, offline: false, logger, stopping);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.CorrelationIndexUnavailable(exception, tableName);
        }
    }
}
