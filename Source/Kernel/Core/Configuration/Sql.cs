// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the configuration for the SQL storage backends.
/// </summary>
public class Sql
{
    /// <summary>
    /// Gets the interval in seconds between polls of the database for live, database-watching queries.
    /// </summary>
    /// <remarks>
    /// Live queries poll the database on this interval and re-emit only when the result actually changes,
    /// unless <see cref="LiveQueryPush"/> lets them listen for changes.
    /// </remarks>
    public int LiveQueryPollIntervalSeconds { get; init; } = 2;

    /// <summary>
    /// Gets whether live queries are woken by a change in the database instead of only polling.
    /// </summary>
    /// <remarks>
    /// Supported for PostgreSQL, where a statement-level trigger on each observed table sends a notification and one
    /// listener connection per database serves every live query. It needs a direct connection to the database: a pooler
    /// in transaction mode, such as PgBouncer, does not support <c language="text">LISTEN</c>. Live queries that cannot listen, and
    /// other providers, keep polling. The default is off.
    /// </remarks>
    public bool LiveQueryPush { get; init; }

    /// <summary>
    /// Gets the interval in seconds between polls of a live query that listens for changes, as a safety net for a missed signal.
    /// </summary>
    public int LiveQueryPushPollIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// Gets the shortest time in milliseconds between two reads of a live query that listens for changes.
    /// </summary>
    /// <remarks>
    /// Every signal reads the observed query again, so on a constantly written table this keeps a live query from reading more
    /// often than polling would.
    /// </remarks>
    public int LiveQueryMinimumIntervalMilliseconds { get; init; } = 250;

    /// <summary>
    /// Gets the finite timeout in seconds for shadow-index CREATE and DROP statements and their reconciliation deadline.
    /// Must be positive. The default is ten minutes; ordinary SQL commands retain their own timeout.
    /// </summary>
    public int ShadowIndexDdlTimeoutSeconds { get; init; } = 600;
}
