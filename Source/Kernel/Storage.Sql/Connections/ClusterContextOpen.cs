// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections;

/// <summary>
/// Opens cluster connections before their first query so a transient open failure cached by the pool's
/// blocking period does not abort startup.
/// </summary>
internal static class ClusterContextOpen
{
    /// <summary>
    /// Opens the connection through EF and leaves it open for the scope. Skips SQLite and other providers
    /// besides SQL Server and PostgreSQL, and contexts whose execution strategy already retries their opens.
    /// </summary>
    /// <param name="context">The cluster context.</param>
    /// <param name="budget">The deadline shared by all open attempts and delays.</param>
    /// <param name="timeProvider">The clock for the retry deadline and delays.</param>
    /// <param name="cancellationToken">Cancels opening or waiting to retry.</param>
    /// <returns>The open operation, or a completed task when pre-opening is skipped.</returns>
    internal static Task Open(DbContext context, TimeSpan budget, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        if (context.Database.GetDbConnection() is not (SqlConnection or NpgsqlConnection) ||
            context.Database.CreateExecutionStrategy().RetriesOnFailure)
        {
            return Task.CompletedTask;
        }

        return SqlConnectionOpenRetry.OpenWithin(context.Database.OpenConnectionAsync, budget, timeProvider, cancellationToken);
    }
}
