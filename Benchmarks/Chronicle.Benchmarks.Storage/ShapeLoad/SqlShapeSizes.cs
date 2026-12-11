// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Measures each event table and attributes growth of shared storage without counting it twice.</summary>
/// <param name="provider">The SQL provider.</param>
/// <param name="connectionString">The benchmark database connection string.</param>
/// <param name="sqliteFile">The path to the SQLite event database.</param>
internal sealed class SqlShapeSizes(StorageProvider provider, string connectionString, string sqliteFile)
{
    const string PostgreSqlSize = "SELECT pg_table_size(to_regclass(@table)), pg_indexes_size(to_regclass(@table))";
    const string SqlServerSize = "SELECT COALESCE(SUM(CASE WHEN index_id <= 1 THEN used_page_count ELSE 0 END), 0) * 8192, " +
        "COALESCE(SUM(CASE WHEN index_id > 1 THEN used_page_count ELSE 0 END), 0) * 8192 " +
        "FROM sys.dm_db_partition_stats WHERE object_id = OBJECT_ID(@table, 'U')";

    long _sharedData;
    long _sharedIndexes;

    /// <summary>Measures the bytes attributable to the latest namespace load.</summary>
    /// <param name="table">The event table for the namespace.</param>
    /// <returns>The namespace footprint.</returns>
    public async Task<ShapeStorageSize> Measure(string table)
    {
        if (provider == StorageProvider.Sqlite)
        {
            var length = new FileInfo(sqliteFile).Length;
            var growth = length - _sharedData;
            _sharedData = length;
            return new(growth, -1, "events.db file growth (data and indexes combined)");
        }

        await using DbConnection connection = provider == StorageProvider.PostgreSql
            ? new NpgsqlConnection(connectionString)
            : new SqlConnection(connectionString);
        var token = RunBudget.Current.Token;
        await connection.OpenAsync(token);
        var (data, indexes) = await ReadSize(connection, table, token);
        var (sharedData, sharedIndexes) = await ReadSize(connection, EventSequenceMigrator.NamedTagsTable, token);
        var source = provider == StorageProvider.PostgreSql ? "pg_table_size / pg_indexes_size" : "sys.dm_db_partition_stats used pages";
        var size = new ShapeStorageSize(data + sharedData - _sharedData, indexes + sharedIndexes - _sharedIndexes, $"{source} (includes shared named-tag table growth)");
        _sharedData = sharedData;
        _sharedIndexes = sharedIndexes;
        return size;
    }

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Only constant diagnostic queries; table name is a parameter.")]
    async Task<(long Data, long Indexes)> ReadSize(DbConnection connection, string table, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = provider == StorageProvider.PostgreSql ? PostgreSqlSize : SqlServerSize;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@table";
        parameter.Value = table;
        command.Parameters.Add(parameter);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) throw new InvalidOperationException($"No size reading for {table}.");
        return (reader.GetInt64(0), reader.GetInt64(1));
    }
}
