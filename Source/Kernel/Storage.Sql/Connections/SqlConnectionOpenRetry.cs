// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Runtime.ExceptionServices;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections;

/// <summary>
/// Retries transient failures while opening raw SQL connections, without retrying commands or schema changes.
/// </summary>
internal static class SqlConnectionOpenRetry
{
    static readonly TimeSpan _budget = TimeSpan.FromMinutes(1);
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
    /// Opens a prepared connection within one deadline shared by all attempts and backoff delays.
    /// </summary>
    /// <param name="open">The provider's asynchronous connection open.</param>
    /// <param name="timeProvider">The clock for the deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="TimeoutException">The deadline elapsed without a provider failure to report.</exception>
    internal static async Task Open(Func<CancellationToken, Task> open, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        timeProvider ??= TimeProvider.System;
        using var deadline = new CancellationTokenSource(_budget, timeProvider);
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
                    opening.Token.ThrowIfCancellationRequested();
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
