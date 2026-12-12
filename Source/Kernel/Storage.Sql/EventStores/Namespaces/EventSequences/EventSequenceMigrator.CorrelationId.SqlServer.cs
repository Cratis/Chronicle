// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceMigrator
{
    const int SqlServerLockTimeoutError = 1222;
    const int SqlClientTimeoutError = -2;
    const int RuntimeLockTimeoutMilliseconds = 2000;
    const int RuntimeCommandTimeoutSeconds = 120;
    static readonly TimeSpan _offlineLockWait = TimeSpan.FromHours(12);

    /// <summary>
    /// How a correlation index build treats concurrent writers on SQL Server.
    /// </summary>
    internal enum SqlServerIndexBuild
    {
        /// <summary>The edition cannot build the index online.</summary>
        Offline = 0,

        /// <summary>The edition builds online; the build waits for locks under the runtime lock timeout.</summary>
        Online = 1,

        /// <summary>The edition builds online and can wait at low priority for the locks it needs.</summary>
        OnlineLowPriority = 2
    }

    /// <summary>
    /// Gets or sets a build kind that replaces the one detected from the server, for specifications.
    /// </summary>
    internal static AsyncLocal<SqlServerIndexBuild?> SqlServerBuildOverride { get; } = new();

    /// <summary>
    /// Classifies a SQL Server by what it can do for an index build.
    /// </summary>
    /// <param name="engineEdition">The EngineEdition server property.</param>
    /// <param name="majorVersion">The ProductMajorVersion server property.</param>
    /// <returns>The kind of build the server supports.</returns>
    internal static SqlServerIndexBuild ClassifySqlServer(int engineEdition, int majorVersion) => engineEdition switch
    {
        5 or 8 => SqlServerIndexBuild.OnlineLowPriority,
        3 => majorVersion >= 16 ? SqlServerIndexBuild.OnlineLowPriority : SqlServerIndexBuild.Online,
        _ => SqlServerIndexBuild.Offline
    };

#pragma warning disable CA2100 // Catalog values are parameters; DDL identifiers are delimited by the provider.
    static async Task<bool> EnsureSqlServerCorrelationIndex(EventSequenceDbContext context, bool offline, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var sql = context.GetService<ISqlGenerationHelper>();
        var tableName = context.TableName;
        var indexName = CorrelationIndexName(tableName);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = offline ? 0 : RuntimeCommandTimeoutSeconds;
        command.CommandText = "SELECT SCHEMA_NAME()";
        var schema = (string)(await command.ExecuteScalarAsync(cancellationToken))!;

        var schemaLock = SqlServerDatabaseSchemaLock.Instance;
        var resource = $"Cratis.Chronicle.CorrelationIndex:{schema}:{indexName}";
        try
        {
            await schemaLock.Acquire(connection, resource, offline ? _offlineLockWait : TimeSpan.Zero, cancellationToken);
        }
        catch (DatabaseSchemaLockNotAcquired exception) when (!offline && exception.Outcome == DatabaseSchemaLockOutcome.Timeout)
        {
            return false;
        }

        try
        {
            // A computed column and its index need these options, and a session that opted out would fail the DDL with error 1934.
            command.CommandText = "SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON; SET QUOTED_IDENTIFIER ON; SET NUMERIC_ROUNDABORT OFF;";
            await command.ExecuteNonQueryAsync(cancellationToken);
            if (!offline)
            {
                command.CommandText = $"SET LOCK_TIMEOUT {RuntimeLockTimeoutMilliseconds}";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return await BuildSqlServerCorrelationIndex(command, sql.DelimitIdentifier(tableName, schema), sql.DelimitIdentifier(indexName), indexName, offline, cancellationToken);
        }
        catch (SqlException exception) when (!offline && IsSqlServerTimeout(exception))
        {
            return false;
        }
        finally
        {
            try
            {
                if (!offline)
                {
                    command.Transaction = null;
                    command.Parameters.Clear();
                    command.CommandText = "SET LOCK_TIMEOUT -1";
                    await command.ExecuteNonQueryAsync(CancellationToken.None);
                }
            }
            finally
            {
                await schemaLock.Release(connection, resource);
            }
        }
    }

    static async Task<bool> BuildSqlServerCorrelationIndex(DbCommand command, string table, string index, string indexName, bool offline, CancellationToken cancellationToken)
    {
        command.CommandText = "SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID(@table) AND name = @name";
        command.AddName("table", table);
        command.AddName("name", SqlServerCorrelation.KeyColumn);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
        {
            // Not persisted: adding it changes metadata only, however large the table is.
            command.Parameters.Clear();
            command.CommandText = $"ALTER TABLE {table} ADD {SqlServerCorrelation.KeyColumn} AS CAST([{nameof(EventEntry.CorrelationId)}] AS NVARCHAR({SqlServerCorrelation.KeyLength}))";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        command.Parameters.Clear();
        command.CommandText = "SELECT COUNT(*) FROM sys.indexes WHERE object_id = OBJECT_ID(@table) AND name = @name";
        command.AddName("table", table);
        command.AddName("name", indexName);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) > 0)
        {
            return true;
        }

        command.Parameters.Clear();
        var createIndex = $"CREATE INDEX {index} ON {table} ([{SqlServerCorrelation.KeyColumn}])";
        var build = SqlServerBuildOverride.Value ?? await DetectSqlServerBuild(command, cancellationToken);
        if (build != SqlServerIndexBuild.Offline && await TryBuildSqlServerIndexOnline(command, createIndex, build, offline, cancellationToken))
        {
            return true;
        }

        if (offline)
        {
            command.CommandTimeout = 0;
            command.CommandText = createIndex;
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }

        return await IndexEmptySqlServerTable(command, table, createIndex, cancellationToken);
    }

    static async Task<SqlServerIndexBuild> DetectSqlServerBuild(DbCommand command, CancellationToken cancellationToken)
    {
        command.CommandText = "SELECT CAST(SERVERPROPERTY('EngineEdition') AS int), CAST(SERVERPROPERTY('ProductMajorVersion') AS int)";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return ClassifySqlServer(reader.GetInt32(0), await reader.IsDBNullAsync(1, cancellationToken) ? 0 : reader.GetInt32(1));
    }

    static async Task<bool> TryBuildSqlServerIndexOnline(DbCommand command, string createIndex, SqlServerIndexBuild build, bool offline, CancellationToken cancellationToken)
    {
        var options = build == SqlServerIndexBuild.OnlineLowPriority
            ? "ONLINE = ON (WAIT_AT_LOW_PRIORITY (MAX_DURATION = 1 MINUTES, ABORT_AFTER_WAIT = SELF))"
            : "ONLINE = ON";
        command.CommandText = $"{createIndex} WITH ({options})";
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }
        catch (SqlException exception) when (offline || !IsSqlServerTimeout(exception))
        {
            // SQL Server refused to build this index online; the offline rule applies.
            return false;
        }
    }

    static async Task<bool> IndexEmptySqlServerTable(DbCommand command, string table, string createIndex, CancellationToken cancellationToken)
    {
        await using var transaction = await command.Connection!.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        command.Transaction = transaction;
        command.CommandText = $"SELECT TOP 1 1 FROM {table} WITH (UPDLOCK, HOLDLOCK)";
        if (await command.ExecuteScalarAsync(cancellationToken) is not null)
        {
            return false;
        }

        command.CommandText = createIndex;
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
#pragma warning restore CA2100

    static bool IsSqlServerTimeout(SqlException exception) => exception.Number is SqlServerLockTimeoutError or SqlClientTimeoutError;
}
