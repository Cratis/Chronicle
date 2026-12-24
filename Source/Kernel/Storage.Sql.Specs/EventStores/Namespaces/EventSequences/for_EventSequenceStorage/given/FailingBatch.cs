// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// Fails the first batch that saves events, either after its rows are written or after it is committed.
/// </summary>
/// <param name="failure">The failure to throw.</param>
/// <param name="afterCommit">Whether to fail after the commit instead of before it.</param>
public sealed class FailingBatch(Exception failure, bool afterCommit = false) : SaveChangesInterceptor, IDbTransactionInterceptor, IDbCommandInterceptor
{
    bool _savedEvents;
    bool _failed;

    /// <summary>
    /// Gets how many times events were saved.
    /// </summary>
    public int Saves { get; private set; }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _savedEvents = eventData.Context!.ChangeTracker.Entries<EventEntry>().Any();
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_savedEvents)
        {
            Saves++;
            FailOnce(!afterCommit);
        }

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        FailOnce(afterCommit && _savedEvents);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        FailAfterImplicitCommit(command);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        FailAfterImplicitCommit(command);
        return ValueTask.FromResult(result);
    }

    /// <summary>A save that is a single statement runs without a transaction, so the statement itself is the commit.</summary>
    /// <param name="command">The executed command.</param>
    void FailAfterImplicitCommit(DbCommand command) => FailOnce(afterCommit && _savedEvents && command.Transaction is null);

    void FailOnce(bool due)
    {
        if (due && !_failed)
        {
            _failed = true;
            throw failure;
        }
    }
}
