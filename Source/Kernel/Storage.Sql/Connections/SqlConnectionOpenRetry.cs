// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Runtime.ExceptionServices;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections;

/// <summary>
/// Retries transient failures while opening SQL connections or running idempotent reads, without retrying
/// writes or schema changes.
/// </summary>
internal static class SqlConnectionOpenRetry
{
    /// <summary>
    /// The deadline shared by all attempts and backoff delays of one operation.
    /// </summary>
    /// <remarks>
    /// Sized to outlast a startup outage with margin: on a three-node SQL Server cluster a silo has seen transient open
    /// failures for about a minute, and SqlClient's pool blocking period (5 s doubling up to 60 s) fails opens without
    /// reaching the server, so the first real attempt after such an outage can come about 75 s after the first failure.
    /// </remarks>
    internal static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);

    static readonly TimeSpan _firstDelay = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _maxDelay = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Opens a prepared connection, retrying only for networked SQL providers.
    /// </summary>
    /// <param name="connection">The prepared connection.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    internal static Task Open(DbConnection connection, CancellationToken cancellationToken = default) =>
        connection is SqlConnection or NpgsqlConnection
            ? Open(connection.OpenAsync, cancellationToken: cancellationToken)
            : connection.OpenAsync(cancellationToken);

    /// <summary>
    /// Opens an EF-managed connection, retrying only for networked SQL providers.
    /// </summary>
    /// <remarks>
    /// Once EF opens successfully, the caller must get its matching close even if cancellation raced the open.
    /// </remarks>
    /// <param name="database">The facade that owns opening and closing the connection.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    internal static Task Open(DatabaseFacade database, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default) =>
        database.GetDbConnection() is SqlConnection or NpgsqlConnection
            ? OpenCore(database.OpenConnectionAsync, timeProvider, cancellationToken)
            : database.OpenConnectionAsync(cancellationToken);

    /// <summary>
    /// Opens a prepared connection within one deadline shared by all attempts and backoff delays.
    /// </summary>
    /// <param name="open">The provider's asynchronous connection open.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">The deadline elapsed without a provider failure to report.</exception>
    internal static Task Open(Func<CancellationToken, Task> open, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default) =>
        OpenCore(
            async token =>
            {
                await open(token);
                token.ThrowIfCancellationRequested();
            },
            timeProvider,
            cancellationToken);

    /// <summary>
    /// Runs an idempotent read, including opening its connection, within the same deadline and backoff as an open.
    /// </summary>
    /// <typeparam name="TResult">The type of the read result.</typeparam>
    /// <param name="read">The read. It must be safe to run again after a transient failure.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels reading or waiting to retry.</param>
    /// <returns>The result of the first successful attempt.</returns>
    internal static async Task<TResult> Read<TResult>(Func<CancellationToken, Task<TResult>> read, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        var result = default(TResult)!;
        await Open(async token => result = await read(token), timeProvider, cancellationToken);
        return result;
    }

    static async Task OpenCore(Func<CancellationToken, Task> open, TimeProvider? timeProvider, CancellationToken cancellationToken)
    {
        timeProvider ??= TimeProvider.System;
        using var deadline = new CancellationTokenSource(Budget, timeProvider);
        using var opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        Exception? lastFailure = null;
        var delay = _firstDelay;

        try
        {
            while (true)
            {
                opening.Token.ThrowIfCancellationRequested();
                try
                {
                    await open(opening.Token);
                    return;
                }
                catch (Exception error) when (IsTransient(error))
                {
                    lastFailure = error;
                }

                await Task.Delay(delay, timeProvider, opening.Token);
                delay = delay < _maxDelay ? delay * 2 : _maxDelay;
            }
        }
        catch (OperationCanceledException error) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            if (lastFailure is not null)
            {
                // Report the provider failure, not the internal deadline that stopped further attempts.
                ExceptionDispatchInfo.Throw(lastFailure);
            }

            throw new TimeoutException("The SQL connection did not open within the retry budget.", error);
        }
    }

    static bool IsTransient(Exception error) => error switch
    {
        // Without a retrying execution strategy, EF Core wraps a failure its provider classifies as transient in an
        // InvalidOperationException. Classify the provider failure itself, including its access-denial checks.
        InvalidOperationException { InnerException: DbException provider } => IsTransient(provider),

        // A context configured with a retrying execution strategy gives up after its own retry count, which can end
        // before the outage does. Keep retrying within this budget when the last provider failure was transient.
        RetryLimitExceededException { InnerException: { } inner } => IsTransient(inner),
        SqlException sql => IsTransientSqlServer(sql),
        NpgsqlException postgres => postgres.IsTransient,
        TimeoutException => true,
        _ => false
    };

    static bool IsTransientSqlServer(SqlException exception)
    {
        var errors = exception.Errors.Cast<SqlError>();

        // 4060 can also mean a database is missing. These opens target a configured or known database;
        // treat it as denied access, even when SqlClient also reports a transient transport error.
        return !errors.Any(error => error.Number is 229 or 297 or 916 or 4060 or 18452 or 18456 or 18470 or 18486 or 18487 or 18488) &&
            (exception.IsTransient || errors.Any(error => SqlStorageErrorClassifier.IsTransientSqlServerNumber(error.Number)));
    }
}
