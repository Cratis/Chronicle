// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceMigrator
{
    const int CorrelationIndexTimeoutSeconds = 30;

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

#pragma warning disable CA2100 // Catalog values are parameters; DDL identifiers are delimited by the provider.
    static async Task EnsurePostgreSqlCorrelationIndex(DbConnection connection, ISqlGenerationHelper sql, string tableName, CancellationToken cancellationToken)
    {
        var indexName = CorrelationIndexName(tableName);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = CorrelationIndexTimeoutSeconds;
        command.CommandText = "SELECT current_schema()";
        if (await command.ExecuteScalarAsync(cancellationToken) is not string schema)
        {
            return;
        }

        // A concurrent build is marked invalid while in progress. Keep other kernels from treating it as abandoned
        // without holding the database-wide schema lock during the build.
        var schemaLock = PostgreSqlDatabaseSchemaLock.Instance;
        var resource = $"Cratis.Chronicle.CorrelationIndex:{schema}:{indexName}";
        await schemaLock.Acquire(connection, resource, TimeSpan.Zero, cancellationToken);
        try
        {
            command.CommandText = "SELECT i.indisvalid FROM pg_index i " +
                "JOIN pg_class ix ON ix.oid = i.indexrelid " +
                "JOIN pg_class t ON t.oid = i.indrelid AND t.relnamespace = ix.relnamespace " +
                "JOIN pg_namespace n ON n.oid = ix.relnamespace " +
                "WHERE n.nspname = @schema AND t.relname = @table AND ix.relname = @index";
            command.AddName("schema", schema);
            command.AddName("table", tableName);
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

    static async Task EnsureSqliteCorrelationIndex(DbConnection connection, ISqlGenerationHelper sql, string tableName, CancellationToken cancellationToken)
    {
        var indexName = CorrelationIndexName(tableName);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = CorrelationIndexTimeoutSeconds;

        // SQLite can interpret a quoted missing column as a string literal, creating an expression index instead.
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM pragma_table_xinfo(@table) WHERE name = @column) " +
            "AND NOT EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'index' AND tbl_name = @table AND name = @index)";
        command.AddName("table", tableName);
        command.AddName("column", nameof(EventEntry.CorrelationId));
        command.AddName("index", indexName);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
        {
            return;
        }

        command.Parameters.Clear();
        command.CommandText = $"CREATE INDEX IF NOT EXISTS {sql.DelimitIdentifier(indexName)} ON {sql.DelimitIdentifier(tableName)} ({sql.DelimitIdentifier(nameof(EventEntry.CorrelationId))})";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
#pragma warning restore CA2100

    async Task EnsureCorrelationIndex(EventSequenceDbContext context, string tableName)
    {
        // SQL Server's NVARCHAR(MAX) cannot be an index key; an indexable representation is a follow-up to #6562.
        var postgres = context.Database.IsNpgsql();
        if (!postgres && !context.Database.IsSqlite())
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(CorrelationIndexTimeoutSeconds));
            await context.Database.OpenConnectionAsync(timeout.Token);
            try
            {
                var sql = context.GetService<ISqlGenerationHelper>();
                var connection = context.Database.GetDbConnection();
                if (postgres)
                {
                    await EnsurePostgreSqlCorrelationIndex(connection, sql, tableName, timeout.Token);
                }
                else
                {
                    await EnsureSqliteCorrelationIndex(connection, sql, tableName, timeout.Token);
                }
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
        catch (Exception exception)
        {
            logger.CorrelationIndexUnavailable(exception, tableName);
        }
    }
}
