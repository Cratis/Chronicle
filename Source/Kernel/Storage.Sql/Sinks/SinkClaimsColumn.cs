// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Globalization;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

#pragma warning disable EF1002 // Only delimited identifiers and generated parameter placeholders are interpolated.

/// <summary>
/// Accesses the claim column without mapping it into the read model.
/// </summary>
/// <param name="context">The context for the read model table.</param>
internal sealed class SinkClaimsColumn(ReadModelDbContext context)
{
    readonly ISqlGenerationHelper _sql = context.GetService<ISqlGenerationHelper>();

    string Table => _sql.DelimitIdentifier(PrimaryKeyNames.TableIdentifier(context.Database.GetDatabaseType(), context.TableName));

    string Column => _sql.DelimitIdentifier(SinkClaims.Column);

    string OrdinalColumn => context.Database.IsSqlServer() ? $"{Column} COLLATE Latin1_General_100_BIN2" : Column;

    string Key => _sql.DelimitIdentifier(context.Columns.Single(column => column.IsKey).Name);

    string Concat => context.Database.IsSqlServer() ? "+" : "||";

    /// <summary>
    /// Checks whether the read model has its own property with the name of the claim column.
    /// </summary>
    /// <param name="context">The context for the read model table.</param>
    /// <returns>True if the names collide.</returns>
    internal static bool Collides(ReadModelDbContext context) =>
        context.Columns.Any(column => string.Equals(column.Name, SinkClaims.Column, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Checks whether a failure means that the table has no claim column.
    /// </summary>
    /// <param name="exception">The failure to check.</param>
    /// <returns>True if the claim column is missing.</returns>
    internal static bool IsMissing(Exception exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.UndefinedColumn && postgres.MessageText.Contains(SinkClaims.Column, StringComparison.Ordinal),
        SqlException sql => sql.Number == 207 && sql.Message.Contains(SinkClaims.Column, StringComparison.Ordinal),
        SqliteException sqlite => sqlite.SqliteErrorCode == 1 && sqlite.Message.Contains(SinkClaims.Column, StringComparison.Ordinal),
        _ => false
    };

    /// <summary>
    /// Gets the type of the claim column.
    /// </summary>
    /// <param name="databaseType">The type of database.</param>
    /// <returns>The database type name.</returns>
    internal static string StoreType(DatabaseType databaseType) => databaseType == DatabaseType.SqlServer ? "nvarchar(max)" : "text";

    /// <summary>
    /// Checks whether the table has the claim column.
    /// </summary>
    /// <returns>True if the column exists.</returns>
    internal Task<bool> Exists()
    {
        var physicalName = PrimaryKeyNames.TableIdentifier(context.Database.GetDatabaseType(), context.TableName);
        var valueAlias = _sql.DelimitIdentifier("Value");
        if (context.Database.IsNpgsql())
        {
            return context.Database.SqlQueryRaw<int>($"SELECT 1 AS {valueAlias} FROM pg_attribute WHERE attrelid = to_regclass({{0}}) AND attname = {{1}} AND NOT attisdropped", Table, SinkClaims.Column).AnyAsync();
        }

        if (context.Database.IsSqlServer())
        {
            return context.Database.SqlQueryRaw<int>($"SELECT 1 AS {valueAlias} FROM sys.columns WHERE object_id = OBJECT_ID({{0}}) AND name = {{1}}", Table, SinkClaims.Column).AnyAsync();
        }

        return context.Database.SqlQueryRaw<int>($"SELECT 1 AS {valueAlias} FROM pragma_table_xinfo({{0}}) WHERE name = {{1}}", physicalName, SinkClaims.Column).AnyAsync();
    }

    /// <summary>
    /// Adds the claim column without waiting long for a lock on the table.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task Add()
    {
        var alter = $"ALTER TABLE {Table} ADD {Column} {StoreType(context.Database.GetDatabaseType())} NULL";
        if (context.Database.IsNpgsql())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '250ms'");
            await context.Database.ExecuteSqlRawAsync(alter);
            await transaction.CommitAsync();
            return;
        }

        if (context.Database.IsSqlServer())
        {
            // SQL Server's lock timeout is session-scoped. Preserve it on this connection only.
            await context.Database.OpenConnectionAsync();
            try
            {
                var original = await context.Database.SqlQueryRaw<int>("SELECT @@LOCK_TIMEOUT AS [Value]").ToListAsync();
                await context.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 250");
                try
                {
                    await context.Database.ExecuteSqlRawAsync(alter);
                }
                finally
                {
                    await context.Database.ExecuteSqlRawAsync(string.Create(CultureInfo.InvariantCulture, $"SET LOCK_TIMEOUT {original.Single()}"));
                }
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }

            return;
        }

        var timeout = context.Database.GetCommandTimeout();
        context.Database.SetCommandTimeout(1);
        try
        {
            await context.Database.ExecuteSqlRawAsync(alter);
        }
        finally
        {
            context.Database.SetCommandTimeout(timeout);
        }
    }

    /// <summary>
    /// Adds a claim to an existing row that does not hold it.
    /// </summary>
    /// <param name="key">The key of the row.</param>
    /// <param name="token">The claim to add.</param>
    /// <returns>The number of rows changed.</returns>
    internal Task<int> Append(object key, string token) => context.Database.ExecuteSqlRawAsync(
        $"UPDATE {Table} SET {Column} = COALESCE({Column}, '') {Concat} {{0}} WHERE {Key} = @key0 AND ({Column} IS NULL OR {OrdinalColumn} NOT LIKE {{1}})",
        token,
        $"%{token}%",
        KeyParameter(key, 0));

    /// <summary>
    /// Reads the claims on a row.
    /// </summary>
    /// <param name="key">The key of the row.</param>
    /// <returns>Whether the row exists, and its claims.</returns>
    internal async Task<(bool Exists, string? Claims)> Read(object key)
    {
        var rows = await context.Database.SqlQueryRaw<string>($"SELECT COALESCE({Column}, '') AS {_sql.DelimitIdentifier("Value")} FROM {Table} WHERE {Key} = @key0", KeyParameter(key, 0)).ToListAsync();
        return rows.Count == 0 ? (false, null) : (true, rows[0]);
    }

    /// <summary>
    /// Removes claims from rows.
    /// </summary>
    /// <param name="keys">The keys of the rows.</param>
    /// <param name="tokens">The claims to remove.</param>
    /// <returns>Awaitable task.</returns>
    internal Task Replace(object[] keys, string[] tokens)
    {
        var edited = OrdinalColumn;
        for (var i = 0; i < tokens.Length; i++)
        {
            edited = string.Create(CultureInfo.InvariantCulture, $"REPLACE({edited}, {{{i}}}, '')");
        }

        var parameters = keys.Select(KeyParameter).ToArray();
        var keyList = string.Join(", ", parameters.Select(parameter => parameter.ParameterName));
        return context.Database.ExecuteSqlRawAsync($"UPDATE {Table} SET {Column} = NULLIF({edited}, '') WHERE {Key} IN ({keyList}) AND {Column} IS NOT NULL", [.. tokens, .. parameters]);
    }

    /// <summary>
    /// Removes all claims from a row while its content is replaced.
    /// </summary>
    /// <param name="key">The key of the row.</param>
    /// <param name="transaction">The transaction that replaces the row.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task ClearInReplacement(object key, IDbContextTransaction transaction)
    {
        if (!context.Database.IsNpgsql())
        {
            if (await Exists())
            {
                await Clear(key);
            }

            return;
        }

        // A serializable snapshot can predate the ALTER even though the table is now locked.
        // Resolve the actual column in the UPDATE, undoing just that statement if it is absent.
        const string savepoint = "before_clearing_claims";
        await transaction.CreateSavepointAsync(savepoint);
        try
        {
            await Clear(key);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            await transaction.RollbackToSavepointAsync(savepoint);
        }

        await transaction.ReleaseSavepointAsync(savepoint);
    }

    Task<int> Clear(object key) => context.Database.ExecuteSqlRawAsync(
        $"UPDATE {Table} SET {Column} = NULL WHERE {Key} = @key0 AND {Column} IS NOT NULL", KeyParameter(key, 0));

    DbParameter KeyParameter(object value, int index)
    {
        using var command = context.Database.GetDbConnection().CreateCommand();
        var key = context.Entries.EntityType.FindPrimaryKey()!.Properties.Single();
        return key.GetRelationalTypeMapping().CreateParameter(command, string.Create(CultureInfo.InvariantCulture, $"@key{index}"), value);
    }
}
