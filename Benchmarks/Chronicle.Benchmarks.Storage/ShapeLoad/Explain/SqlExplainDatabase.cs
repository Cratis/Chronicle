// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Opens the provider host's isolated SQL fixture for explain and catalogue reads.</summary>
/// <param name="provider">The fixture engine.</param>
/// <param name="connectionString">The host-owned fixture connection.</param>
internal sealed class SqlExplainDatabase(StorageProvider provider, string connectionString)
{
    /// <summary>Gets the fixture engine.</summary>
    internal StorageProvider Provider => provider;

    /// <summary>Gets the existing SQL explain adapter.</summary>
    internal SqlPlanQueries Plans => new(provider, connectionString);

    /// <summary>Executes maintenance on an existing fixture connection.</summary>
    /// <param name="connection">The fixture connection.</param>
    /// <param name="transaction">The optional rollback transaction.</param>
    /// <param name="sql">The maintenance statement.</param>
    /// <param name="cancellationToken">The operation budget.</param>
    /// <returns>The execution task.</returns>
    internal static async Task Execute(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = Command(connection, transaction, sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Creates a bounded command on the fixture connection.</summary>
    /// <param name="connection">The fixture connection.</param>
    /// <param name="transaction">The optional rollback transaction.</param>
    /// <param name="sql">The statement.</param>
    /// <returns>The configured command.</returns>
    [SuppressMessage("Security", "CA2100", Justification = "Only quoted fixture DDL, fixed catalog queries, and captured parameterized kernel SELECTs are used.")]
    internal static DbCommand Command(DbConnection connection, DbTransaction? transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.CommandTimeout = 30;
        return command;
    }

    /// <summary>Quotes a fixture identifier for this engine.</summary>
    /// <param name="value">The identifier.</param>
    /// <returns>The delimited identifier.</returns>
    internal string Identifier(string value) => provider == StorageProvider.SqlServer
        ? $"[{value.Replace("]", "]]", StringComparison.Ordinal)}]"
        : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    /// <summary>Opens a fixture connection.</summary>
    /// <param name="cancellationToken">The operation budget.</param>
    /// <returns>The open connection.</returns>
    internal async Task<DbConnection> Open(CancellationToken cancellationToken)
    {
        DbConnection connection = provider switch
        {
            StorageProvider.Sqlite => new SqliteConnection(connectionString),
            StorageProvider.PostgreSql => new NpgsqlConnection(connectionString),
            _ => new SqlConnection(connectionString)
        };
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Executes fixture-only maintenance SQL.</summary>
    /// <param name="sql">The statement.</param>
    /// <param name="cancellationToken">The operation budget.</param>
    /// <returns>The execution task.</returns>
    internal async Task Execute(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await Open(cancellationToken);
        await Execute(connection, null, sql, cancellationToken);
    }

    /// <summary>Reads fixture catalogue rows.</summary>
    /// <typeparam name="T">The returned row type.</typeparam>
    /// <param name="sql">The catalogue statement.</param>
    /// <param name="table">Optional name to bind to the table parameter.</param>
    /// <param name="read">The row projection.</param>
    /// <param name="cancellationToken">The operation budget.</param>
    /// <returns>The projected rows.</returns>
    internal async Task<List<T>> Read<T>(string sql, string table, Func<DbDataReader, T> read, CancellationToken cancellationToken)
    {
        await using var connection = await Open(cancellationToken);
        await using var command = Command(connection, null, sql);
        if (table.Length != 0) SqlPlanQueries.AddParameter(command, new("@table", table, System.Data.DbType.String, null));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<T>();
        while (await reader.ReadAsync(cancellationToken)) values.Add(read(reader));
        return values;
    }
}
