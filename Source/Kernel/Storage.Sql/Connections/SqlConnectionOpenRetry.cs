// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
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

    /// <summary>
    /// The retry deadline for cluster connections opened on the request path.
    /// </summary>
    /// <remarks>
    /// Outlasts SqlClient's first 5 s pool blocking period so a real attempt can follow it, without waiting through
    /// the next 10 s block or exceeding a typical HTTP timeout. Startup and lease callers keep <see cref="Budget"/>.
    /// </remarks>
    internal static readonly TimeSpan RequestBudget = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long an open right after provisioning keeps retrying SQL Server error 4060.
    /// </summary>
    /// <remarks>
    /// A database that this or another node has just created can refuse logins with 4060 until it is online. Outside this
    /// window, and for every other open, 4060 means a missing database or denied access and is not retried.
    /// </remarks>
    internal static readonly TimeSpan ProvisionedDatabaseGrace = TimeSpan.FromSeconds(30);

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
        Open(database, TimeSpan.Zero, timeProvider, cancellationToken);

    /// <summary>
    /// Opens an EF-managed connection, retrying only for networked SQL providers, and also retries SQL Server error 4060
    /// within <paramref name="missingDatabaseGrace"/> of the first attempt.
    /// </summary>
    /// <param name="database">The facade that owns opening and closing the connection.</param>
    /// <param name="missingDatabaseGrace">How long to treat 4060 as a database still coming online.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    internal static Task Open(DatabaseFacade database, TimeSpan missingDatabaseGrace, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default) =>
        database.GetDbConnection() is SqlConnection or NpgsqlConnection
            ? OpenCore(database.OpenConnectionAsync, new(Budget, missingDatabaseGrace), timeProvider, cancellationToken)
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
        Open(open, TimeSpan.Zero, timeProvider, cancellationToken);

    /// <summary>
    /// Opens a connection to a database that may have just been created, retrying SQL Server error 4060 within
    /// <paramref name="missingDatabaseGrace"/> of the first attempt as well as transient failures.
    /// </summary>
    /// <param name="open">The provider's asynchronous connection open.</param>
    /// <param name="missingDatabaseGrace">How long to treat 4060 as a database still coming online.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">The deadline elapsed without a provider failure to report.</exception>
    internal static Task Open(Func<CancellationToken, Task> open, TimeSpan missingDatabaseGrace, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default) =>
        OpenWithCancellationCheck(open, new(Budget, missingDatabaseGrace), timeProvider, cancellationToken);

    /// <summary>
    /// Opens a prepared connection with transient retries within the specified budget.
    /// </summary>
    /// <param name="open">The provider's asynchronous connection open.</param>
    /// <param name="budget">The deadline shared by all attempts and delays.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">The deadline elapsed without a provider failure to report.</exception>
    internal static Task OpenWithin(Func<CancellationToken, Task> open, TimeSpan budget, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default) =>
        OpenWithCancellationCheck(open, new(budget, TimeSpan.Zero), timeProvider, cancellationToken);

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

    /// <summary>
    /// Decide whether a provider failure is transient, looking through the wrappers EF Core adds.
    /// </summary>
    /// <param name="error">The failure.</param>
    /// <param name="databaseMayBeComingOnline">Whether a missing database may still be coming online.</param>
    /// <returns>Whether the same operation can succeed later.</returns>
    internal static bool IsTransient(Exception error, bool databaseMayBeComingOnline) => error switch
    {
        // Without a retrying execution strategy, EF Core wraps a failure its provider classifies as transient in an
        // InvalidOperationException. Classify the provider failure itself, including its access-denial checks.
        InvalidOperationException { InnerException: DbException or TimeoutException } => IsTransient(error.InnerException, databaseMayBeComingOnline),

        // A context configured with a retrying execution strategy gives up after its own retry count, which can end
        // before the outage does. Keep retrying within this budget when the last provider failure was transient.
        RetryLimitExceededException { InnerException: { } inner } => IsTransient(inner, databaseMayBeComingOnline),
        SqlException sql => IsTransientSqlServer(sql, databaseMayBeComingOnline),
        NpgsqlException postgres => postgres.IsTransient,
        TimeoutException => true,
        _ => false
    };

    static Task OpenWithCancellationCheck(Func<CancellationToken, Task> open, OpenPolicy policy, TimeProvider? timeProvider, CancellationToken cancellationToken) =>
        OpenCore(
            async token =>
            {
                await open(token);
                token.ThrowIfCancellationRequested();
            },
            policy,
            timeProvider,
            cancellationToken);

    static async Task OpenCore(Func<CancellationToken, Task> open, OpenPolicy policy, TimeProvider? timeProvider, CancellationToken cancellationToken)
    {
        timeProvider ??= TimeProvider.System;
        var started = timeProvider.GetTimestamp();
        using var deadline = new CancellationTokenSource(policy.Budget, timeProvider);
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
                catch (Exception error) when (IsTransient(error, timeProvider.GetElapsedTime(started) < policy.MissingDatabaseGrace))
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

    static bool IsTransientSqlServer(SqlException exception, bool databaseMayBeComingOnline)
    {
        var errors = exception.Errors.Cast<SqlError>().ToArray();
        if (errors.Any(error => error.Number is 229 or 297 or 916 or 18452 or 18456 or 18470 or 18486 or 18487 or 18488))
        {
            return false;
        }

        // 4060 can also mean a database is missing. These opens target a configured or known database, so treat it as
        // denied access, even when SqlClient also reports a transient transport error. Only an open right after
        // provisioning treats it as a database still coming online, and only within its grace window.
        if (errors.Any(error => error.Number == 4060))
        {
            return databaseMayBeComingOnline;
        }

        return exception.IsTransient || errors.Any(error => SqlStorageErrorClassifier.IsTransientSqlServerNumber(error.Number));
    }

    [StructLayout(LayoutKind.Auto)]
    readonly record struct OpenPolicy(TimeSpan Budget, TimeSpan MissingDatabaseGrace);
}
