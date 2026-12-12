// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions;

/// <summary>
/// Executes native, parameterized upserts for failed partitions in bounded batches.
/// </summary>
internal static class FailedPartitionUpserts
{
    /// <summary>
    /// At five parameters per row, a full batch stays below SQL Server's 2,100-parameter limit.
    /// </summary>
    const int RowsPerStatement = 400;

    /// <summary>
    /// Writes the rows within the caller's transaction and execution strategy.
    /// </summary>
    /// <param name="context">The namespace context.</param>
    /// <param name="rows">The rows to insert or update.</param>
    /// <returns>The asynchronous operation.</returns>
    internal static async Task Write(NamespaceDbContext context, IEnumerable<FailedPartition> rows)
    {
        var entity = context.FailedPartitions.EntityType;
        var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var helper = context.GetService<ISqlGenerationHelper>();
        var table = EscapeFormatIdentifier(helper.DelimitIdentifier(store.Name, store.Schema));
        string[] propertyNames =
        [
            nameof(FailedPartition.Id),
            nameof(FailedPartition.Partition),
            nameof(FailedPartition.ObserverId),
            nameof(FailedPartition.IsResolved),
            nameof(FailedPartition.StateJson)
        ];
        var properties = propertyNames.Select(name => entity.FindProperty(name)!).ToArray();
        var columns = properties.Select(property => EscapeFormatIdentifier(helper.DelimitIdentifier(property.GetColumnName(store)!))).ToArray();
        var mappings = properties.Select(property => property.GetRelationalTypeMapping()).ToArray();

        // The former native upsert fell back to uncommitted tracked changes for an unset key.
        foreach (var batch in rows.Where(row => row.Id != Guid.Empty).Chunk(RowsPerStatement))
        {
            // Use the column mappings so parameters match stored values, including SQLite's Guid text representation.
            await using var command = context.Database.GetDbConnection().CreateCommand();
            var parameters = batch.SelectMany(row => new object[] { row.Id, row.Partition, row.ObserverId, row.IsResolved, row.StateJson })
                .Select((value, index) => mappings[index % columns.Length].CreateParameter(command, helper.GenerateParameterName($"p{index}"), value))
                .ToArray();
            var tuples = string.Join(", ", batch.Select((_, index) => ParameterTuple(index * columns.Length, columns.Length)));
            var sql = context.Database.IsSqlServer()
                ? Merge(table, columns, tuples)
                : Upsert(table, columns, tuples);
            await context.Database.ExecuteSqlAsync(FormattableStringFactory.Create(sql, parameters));
        }
    }

    static string EscapeFormatIdentifier(string identifier) =>
        identifier.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);

    static string ParameterTuple(int offset, int count) =>
        $"({string.Join(", ", Enumerable.Range(offset, count).Select(parameter => $"{{{parameter}}}"))})";

    static string Upsert(string table, string[] columns, string tuples)
    {
        var updates = string.Join(", ", columns.Skip(1).Select(column => $"{column} = excluded.{column}"));
        return $"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES {tuples} ON CONFLICT ({columns[0]}) DO UPDATE SET {updates};";
    }

    static string Merge(string table, string[] columns, string tuples)
    {
        var columnList = string.Join(", ", columns);
        var values = string.Join(", ", columns.Select(column => $"source.{column}"));
        var updates = string.Join(", ", columns.Skip(1).Select(column => $"target.{column} = source.{column}"));
        return $"MERGE {table} WITH (HOLDLOCK) AS target USING (VALUES {tuples}) AS source ({columnList}) ON target.{columns[0]} = source.{columns[0]} " +
            $"WHEN MATCHED THEN UPDATE SET {updates} WHEN NOT MATCHED THEN INSERT ({columnList}) VALUES ({values});";
    }
}
