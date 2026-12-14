// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace Cratis.Chronicle.Benchmarks.SqlEventStorage;

/// <summary>Writes ordinary benchmark rows to the host's EF-mapped events table without using its change tracker.</summary>
sealed class NativeEventWrites
{
    /// <summary>
    /// The columns populated by this workload. Including the remaining null columns would exceed
    /// SQL Server's 2,100-parameter limit for a hundred-row INSERT.
    /// </summary>
    static readonly string[] _properties =
    [
        nameof(EventEntry.SequenceNumber), nameof(EventEntry.CorrelationId), nameof(EventEntry.Causation),
        nameof(EventEntry.CausedBy), nameof(EventEntry.Type), nameof(EventEntry.AppendedGeneration), nameof(EventEntry.Occurred),
        nameof(EventEntry.EventSourceType), nameof(EventEntry.EventSourceId), nameof(EventEntry.EventStreamType),
        nameof(EventEntry.EventStreamId), nameof(EventEntry.Content), nameof(EventEntry.ContentHashes),
        nameof(EventEntry.Compensations), nameof(EventEntry.Tags)
    ];

    readonly Column[] _columns;
    readonly NpgsqlDbType[] _copyTypes;
    readonly string _table;
    readonly string _copy;
    readonly string _insertSingle;
    readonly string _insertBatch;
    readonly string[] _parameterNames;

    /// <summary>Captures the table, columns, and provider conversions from the actual EF model.</summary>
    /// <param name="context">The hosted event sequence context.</param>
    public NativeEventWrites(EventSequenceDbContext context)
    {
        var entity = context.Model.FindEntityType(typeof(EventEntry))!;
        var sql = context.GetService<ISqlGenerationHelper>();
        var table = StoreObjectIdentifier.Table(context.TableName, entity.GetSchema());
        var postgres = context.Database.IsNpgsql();
        _table = sql.DelimitIdentifier(table.Name, table.Schema);
        _columns = _properties.Select(name =>
        {
            var property = entity.FindProperty(name)!;
            return new Column(property.GetColumnName(table)!, property.GetGetter(), property.GetRelationalTypeMapping());
        }).ToArray();
        var columnList = string.Join(", ", _columns.Select(column => sql.DelimitIdentifier(column.Name)));
        _copy = $"COPY {_table} ({columnList}) FROM STDIN (FORMAT BINARY)";
        using var command = new NpgsqlCommand();
        _copyTypes = postgres
            ? _columns.Select(column => ((NpgsqlParameter)column.Mapping.CreateParameter(command, string.Empty, null)).NpgsqlDbType).ToArray()
            : [];
        _parameterNames = Enumerable.Range(1, 100 * _columns.Length).Select(index => postgres ? $"${index}" : $"@p{index}").ToArray();
        _insertSingle = Insert(1);
        _insertBatch = Insert(100);

        string Insert(int count) => $"INSERT INTO {_table} ({columnList}) VALUES " + string.Join(
            ", ",
            _parameterNames.Take(count * _columns.Length).Chunk(_columns.Length).Select(row => $"({string.Join(", ", row)})"));
    }

    /// <summary>Writes the prepared event rows using one native command or bulk operation.</summary>
    /// <param name="context">The context owning the provider connection.</param>
    /// <param name="entries">The ordinary event entries.</param>
    /// <param name="bulk">Whether to use the provider's bulk API instead of an INSERT.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of rows written.</returns>
    public async Task<long> Write(EventSequenceDbContext context, EventEntry[] entries, bool bulk, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        if (!bulk)
        {
            return await Insert(connection, entries, cancellationToken);
        }

        return connection is NpgsqlConnection postgres
            ? await Copy(postgres, entries, cancellationToken)
            : await BulkCopy((SqlConnection)connection, entries, cancellationToken);
    }

    /// <summary>Compares the provider values of the columns written by this profile.</summary>
    /// <param name="expected">The submitted event entry.</param>
    /// <param name="actual">The row read back through EF.</param>
    /// <returns>Whether the mapped values match.</returns>
    public bool HasSameValues(EventEntry expected, EventEntry actual) =>
        _columns.All(column => Equals(column.ProviderValue(expected), column.ProviderValue(actual)));

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Only delimited EF model identifiers and generated placeholders form the SQL; all event values are parameters.")]
    async Task<int> Insert(DbConnection connection, EventEntry[] entries, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = entries.Length == 1 ? _insertSingle : _insertBatch;
        var index = 0;
        foreach (var entry in entries)
        {
            foreach (var column in _columns)
            {
                var name = connection is NpgsqlConnection ? string.Empty : _parameterNames[index];
                command.Parameters.Add(column.Mapping.CreateParameter(command, name, column.Getter.GetClrValue(entry)));
                index++;
            }
        }
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    async Task<long> Copy(NpgsqlConnection connection, EventEntry[] entries, CancellationToken cancellationToken)
    {
        await using var copy = await connection.BeginBinaryImportAsync(_copy, cancellationToken);
        foreach (var entry in entries)
        {
            await copy.StartRowAsync(cancellationToken);
            for (var index = 0; index < _columns.Length; index++)
            {
                await copy.WriteAsync(_columns[index].ProviderValue(entry), _copyTypes[index], cancellationToken);
            }
        }
        return (long)await copy.CompleteAsync(cancellationToken);
    }

    async Task<long> BulkCopy(SqlConnection connection, EventEntry[] entries, CancellationToken cancellationToken)
    {
        using var rows = new DataTable();
        using var copy = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.UseInternalTransaction, null)
        {
            DestinationTableName = _table
        };
        foreach (var column in _columns)
        {
            var type = column.Mapping.Converter?.ProviderClrType ?? column.Mapping.ClrType;
            rows.Columns.Add(column.Name, Nullable.GetUnderlyingType(type) ?? type);
            copy.ColumnMappings.Add(column.Name, column.Name);
        }
        foreach (var entry in entries)
        {
            rows.Rows.Add(Array.ConvertAll(_columns, column => column.ProviderValue(entry)));
        }
        await copy.WriteToServerAsync(rows, cancellationToken);
        return copy.RowsCopied64;
    }

    sealed record Column(string Name, IClrPropertyGetter Getter, RelationalTypeMapping Mapping)
    {
        public object? ProviderValue(EventEntry entry)
        {
            var value = Getter.GetClrValue(entry);
            return Mapping.Converter is { } converter ? converter.ConvertToProvider(value) : value;
        }
    }
}
