// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.for_UniqueConstraintsStorageV2.given;

/// <summary>
/// Fails one operation with an error the kernel's execution strategies retry, once and only after it has been armed.
/// </summary>
public class V2TransientFailure : DbCommandInterceptor, IDbTransactionInterceptor
{
    string? _statement;
    bool _whenStored;
    Func<Task>? _beforeRetry;

    /// <summary>
    /// Gets the error that is thrown.
    /// </summary>
    public TimeoutException Error { get; } = new("The connection was lost");

    /// <summary>
    /// Gets how many transactions were started since the failure was armed.
    /// </summary>
    public int Attempts { get; private set; }

    /// <summary>
    /// Fails after the first statement of a kind, before its transaction is committed.
    /// </summary>
    /// <param name="statement">The leading keyword of the statement.</param>
    /// <param name="beforeRetry">Work to run after the failed attempt has rolled back and before the next one starts.</param>
    public void FailAfter(string statement, Func<Task>? beforeRetry = null)
    {
        _statement = statement;
        _beforeRetry = beforeRetry;
        Attempts = 0;
    }

    /// <summary>
    /// Fails when the write is stored: after its commit, or after a statement that commits by itself.
    /// </summary>
    public void FailWhenStored()
    {
        _whenStored = true;
        Attempts = 0;
    }

    /// <inheritdoc/>
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_statement is not null && SqlCommandText.StartsWithStatement(command.CommandText, _statement))
        {
            _statement = null;
            throw Error;
        }

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (command.Transaction is null && eventData.CommandSource == CommandSource.SaveChanges) FailStoredWrite();
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
    {
        Attempts++;
        if (_statement is null && _beforeRetry is { } beforeRetry)
        {
            _beforeRetry = null;
            await beforeRetry();
        }

        return result;
    }

    /// <inheritdoc/>
    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        FailStoredWrite();
        return Task.CompletedTask;
    }

    void FailStoredWrite()
    {
        if (!_whenStored) return;
        _whenStored = false;
        throw Error;
    }
}
