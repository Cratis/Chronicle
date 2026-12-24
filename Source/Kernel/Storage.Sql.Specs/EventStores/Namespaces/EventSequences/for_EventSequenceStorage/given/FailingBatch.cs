// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// Fails the first batch that saves events, either after its rows are written or after its transaction is committed.
/// </summary>
/// <param name="failure">The failure to throw.</param>
/// <param name="afterCommit">Whether to fail after the commit instead of before it.</param>
public sealed class FailingBatch(Exception failure, bool afterCommit = false) : SaveChangesInterceptor, IDbTransactionInterceptor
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

    void FailOnce(bool due)
    {
        if (due && !_failed)
        {
            _failed = true;
            throw failure;
        }
    }
}
