// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.V2;

/// <summary>
/// Acquires SQLite's writer reservation before reading authority, avoiding deferred read-to-write upgrades.
/// Other providers serialize writers through the conditional authority UPDATE.
/// </summary>
static class V2Transactions
{
    /// <summary>
    /// Runs one transaction inside the execution strategy, each attempt on a context of its own.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="open">Opens a new operation context.</param>
    /// <param name="work">Does the whole transaction and commits it through the given function; returning without it rolls back. It can run more than once.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result of the attempt that completed.</returns>
    internal static async Task<T> Run<T>(Func<V2DbContext> open, Func<V2DbContext, Func<Task>, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        await using var owner = open();
        return await SingleCommit.Execute(owner.Database.CreateExecutionStrategy(), Attempt, cancellationToken);

        async Task<T> Attempt(SingleCommit commit, CancellationToken token)
        {
            await using var context = open();
            await using var transaction = await Begin(context, token);
            return await work(context, Commit, token);

            async Task Commit()
            {
                token.ThrowIfCancellationRequested();
                await commit.Send(transaction);
            }
        }
    }

    /// <summary>
    /// Starts an operation-owned transaction with SQLite's immediate writer reservation.
    /// </summary>
    /// <param name="context">The operation context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The transaction owned by the caller.</returns>
    static async Task<IDbContextTransaction> Begin(V2DbContext context, CancellationToken cancellationToken)
    {
        await context.Database.OpenConnectionAsync(cancellationToken);
        if (context.Database.GetDbConnection() is not SqliteConnection sqlite)
        {
            return await context.Database.BeginTransactionAsync(cancellationToken);
        }

        // This is a new operation-owned connection, never the caller's shared mutable context.
        sqlite.DefaultTimeout = Math.Max(sqlite.DefaultTimeout, 30);
        cancellationToken.ThrowIfCancellationRequested();

        // Microsoft.Data.Sqlite uses BEGIN IMMEDIATE for Serializable (not deferred), and EF owns disposal.
        return await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
    }
}
