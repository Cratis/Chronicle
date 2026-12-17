// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

public class SqlReadCapture : DbCommandInterceptor, IMaterializationInterceptor
{
    readonly ConcurrentQueue<string> _commands = new();
    readonly ConcurrentQueue<(string Command, int Rows)> _readerRows = new();
    int _rows;
    public IReadOnlyList<string> Commands => _commands.ToArray();
    public int Rows => _rows;

    public int ReaderRowsFor(string table) => _readerRows
        .Where(read => IsRead(read.Command.TrimStart()) && read.Command.Contains(table, StringComparison.Ordinal))
        .Sum(read => read.Rows);

    /// <summary>
    /// Includes the recursive CTEs that SQL Server uses for JSON candidate reads.
    /// </summary>
    /// <param name="command">The trimmed SQL command text.</param>
    /// <returns>Whether the statement is a candidate read.</returns>
    static bool IsRead(string command) => command.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) ||
        (command.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) && command.Contains("SELECT", StringComparison.OrdinalIgnoreCase));

    public void Clear()
    {
        _commands.Clear();
        _readerRows.Clear();
        _rows = 0;
    }

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is DynamicReadModelEntity) Interlocked.Increment(ref _rows);
        return entity;
    }

    public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
    {
        // EF counts the final Read() that returns false.
        _readerRows.Enqueue((command.CommandText, Math.Max(0, eventData.ReadCount - 1)));
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        _commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }
}
