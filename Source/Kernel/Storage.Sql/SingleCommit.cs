// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Commits one transaction that an execution strategy may run again until the commit is sent, and never after that.
/// </summary>
/// <remarks>
/// A connection lost during the commit leaves it open whether the transaction was stored. Running it again would then meet
/// its own rows and report them as somebody else's.
/// </remarks>
sealed class SingleCommit
{
    bool _sent;

    SingleCommit()
    {
    }

    /// <summary>
    /// Runs a transaction inside an execution strategy.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="strategy">The strategy of the context that owns the transaction.</param>
    /// <param name="attempt">Runs the whole transaction from a clean state and commits it through <see cref="Send"/>. It can run more than once.</param>
    /// <param name="cancellationToken">Cancels the attempts.</param>
    /// <returns>The result of the attempt that completed.</returns>
    /// <remarks>
    /// A failure after the commit was sent reaches the caller as it was thrown, and the caller decides what the unknown outcome means.
    /// </remarks>
    internal static async Task<T> Execute<T>(IExecutionStrategy strategy, Func<SingleCommit, CancellationToken, Task<T>> attempt, CancellationToken cancellationToken)
    {
        var (result, failure) = await strategy.ExecuteAsync(Run, cancellationToken);
        failure?.Throw();
        return result;

        async Task<(T Result, ExceptionDispatchInfo? Failure)> Run(CancellationToken token)
        {
            var commit = new SingleCommit();
            try
            {
                return (await attempt(commit, token), null);
            }
            catch (Exception error) when (commit._sent)
            {
                // Returned as a value, because the strategy runs the transaction again when it sees a transient failure.
                return (default!, ExceptionDispatchInfo.Capture(error));
            }
        }
    }

    /// <summary>
    /// Sends the commit. It cannot be cancelled, because a cancelled commit may still have been stored.
    /// </summary>
    /// <param name="transaction">The transaction to commit.</param>
    /// <returns>Awaitable task.</returns>
    internal Task Send(IDbContextTransaction transaction)
    {
        _sent = true;
        return transaction.CommitAsync(CancellationToken.None);
    }
}
