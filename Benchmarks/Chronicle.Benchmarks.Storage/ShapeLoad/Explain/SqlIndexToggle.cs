// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Applies fixture DDL and rolls it back or reverses it on disposal.</summary>
/// <param name="database">The benchmark database.</param>
/// <param name="variant">The requested counterfactual.</param>
/// <param name="indexes">The affected indexes.</param>
internal sealed class SqlIndexToggle(SqlExplainDatabase database, IndexVariant variant, CandidateIndex[] indexes) : IIndexToggle
{
    readonly Stack<string> _restores = new();
    DbConnection? _connection;
    DbTransaction? _transaction;
    bool _disposed;

    /// <summary>Gets the transaction to use when explaining a transactional drop.</summary>
    internal DbTransaction? Transaction => _transaction;

    /// <inheritdoc/>
    public async Task Apply()
    {
        var token = RunBudget.Current.Token;
        if (variant == IndexVariant.Create && indexes.Any(index => index.Trigram))
        {
            var installed = await database.Read("SELECT 1 FROM pg_extension WHERE extname='pg_trgm'", string.Empty, row => row.GetInt32(0), token);
            if (installed.Count == 0)
            {
                _restores.Push("DROP EXTENSION IF EXISTS pg_trgm");
                await database.Execute("CREATE EXTENSION pg_trgm", token);
            }
        }
        if (variant == IndexVariant.Remove && database.Provider != StorageProvider.SqlServer)
        {
            _connection = await database.Open(token);
            _transaction = await _connection.BeginTransactionAsync(token);
        }

        foreach (var index in indexes)
        {
            var (apply, restore) = Commands(database, variant, index);
            if (restore is not null) _restores.Push(restore);
            if (_connection is null) await database.Execute(apply, token);
            else await SqlExplainDatabase.Execute(_connection, _transaction, apply, token);
        }

        if (variant == IndexVariant.Create && database.Provider != StorageProvider.SqlServer)
        {
            foreach (var table in indexes.Select(index => index.Table).Distinct(StringComparer.Ordinal))
            {
                await database.Execute($"ANALYZE {database.Identifier(table)}", token);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            if (_transaction is not null) await _transaction.RollbackAsync(cleanup.Token);
            while (_restores.TryPop(out var sql)) await database.Execute(sql, cleanup.Token);
        }
        catch (Exception error)
        {
            throw new IndexRestoreFailed("SQL index restore failed.", error);
        }
        finally
        {
            if (_transaction is not null) await _transaction.DisposeAsync();
            if (_connection is not null) await _connection.DisposeAsync();
        }
    }

    /// <summary>Builds the engine-specific fixture DDL and its inverse.</summary>
    /// <param name="database">The fixture engine.</param>
    /// <param name="variant">The index change.</param>
    /// <param name="index">The affected index.</param>
    /// <returns>The DDL and an optional inverse when rollback is not used.</returns>
    internal static (string Apply, string? Restore) Commands(SqlExplainDatabase database, IndexVariant variant, CandidateIndex index)
    {
        var name = database.Identifier(index.Name);
        var table = database.Identifier(index.Table);
        if (variant == IndexVariant.Remove)
        {
            return database.Provider == StorageProvider.SqlServer
                ? ($"ALTER INDEX {name} ON {table} DISABLE", $"ALTER INDEX {name} ON {table} REBUILD")
                : ($"DROP INDEX {name}", null);
        }

        var columns = string.Join(", ", index.Columns.Select(database.Identifier));
        var definition = index.Trigram ? $"USING gin ({columns} gin_trgm_ops)" : $"({columns})";
        var drop = database.Provider == StorageProvider.SqlServer ? $"DROP INDEX IF EXISTS {name} ON {table}" : $"DROP INDEX IF EXISTS {name}";
        return ($"CREATE INDEX {name} ON {table} {definition}", drop);
    }
}
