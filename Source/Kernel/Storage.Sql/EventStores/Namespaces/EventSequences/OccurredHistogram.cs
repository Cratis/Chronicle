// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Groups events by their UTC histogram bucket in the database.
/// </summary>
public static class OccurredHistogram
{
    /// <summary>
    /// The epoch shift to year one, which starts on a Monday and keeps fixed-width bucket keys nonnegative.
    /// </summary>
    const long SecondsFromYearOneToUnixEpoch = 62_135_596_800;

    /// <summary>
    /// Count the events in each non-empty bucket in the query.
    /// </summary>
    /// <param name="context">The event sequence table context.</param>
    /// <param name="events">The events to count.</param>
    /// <param name="resolution">The bucket size.</param>
    /// <param name="cancellationToken">Cancels the database query.</param>
    /// <returns>The counts ordered by UTC bucket start.</returns>
    public static async Task<HistogramBucket[]> Count(EventSequenceDbContext context, IQueryable<EventEntry> events, HistogramResolution resolution, CancellationToken cancellationToken)
    {
        if (context.Database.IsNpgsql())
        {
            var starts = await Group(PostgreSqlStarts(events, resolution)).ToListAsync(cancellationToken);
            return [.. starts.Select(bucket => new HistogramBucket(bucket.Key, bucket.Count)).OrderBy(bucket => bucket.Occurred)];
        }

        var keys = context.Database.IsSqlite() ? SqliteKeys(events, resolution) : SqlServerKeys(events, resolution);
        var counts = await Group(keys).ToListAsync(cancellationToken);

        return [.. counts.Select(bucket => new HistogramBucket(StartOf(bucket.Key, resolution), bucket.Count)).OrderBy(bucket => bucket.Occurred)];
    }

    /// <summary>
    /// Selects UTC bucket starts using PostgreSQL's native truncation.
    /// </summary>
    /// <param name="events">The events to bucket.</param>
    /// <param name="resolution">The bucket size.</param>
    /// <returns>A query selecting each event's bucket start.</returns>
    internal static IQueryable<DateTimeOffset> PostgreSqlStarts(IQueryable<EventEntry> events, HistogramResolution resolution)
    {
        var field = resolution switch
        {
            HistogramResolution.Minute => "minute",
            HistogramResolution.Day => "day",
            HistogramResolution.Week => "week",
            HistogramResolution.Month => "month",
            _ => "hour"
        };

        return events.Select(entry => EF.Functions.DateTrunc(EF.Constant(field), entry.Occurred, "UTC"));
    }

    /// <summary>
    /// Selects UTC bucket keys using SQL Server's epoch and calendar functions.
    /// </summary>
    /// <param name="events">The events to bucket.</param>
    /// <param name="resolution">The bucket size.</param>
    /// <returns>A query selecting each event's bucket key.</returns>
    internal static IQueryable<long> SqlServerKeys(IQueryable<EventEntry> events, HistogramResolution resolution)
    {
        if (resolution == HistogramResolution.Month)
        {
            return events.Select(entry => (entry.Occurred.UtcDateTime.Year * 12L) + entry.Occurred.UtcDateTime.Month - 1);
        }

        var size = SecondsPerBucket(resolution);
        return events.Select(entry => (entry.Occurred.ToUnixTimeSeconds() + SecondsFromYearOneToUnixEpoch) / EF.Constant(size));
    }

    /// <summary>
    /// Selects UTC bucket keys from SQLite's stored timestamp text.
    /// </summary>
    /// <param name="events">The events to bucket.</param>
    /// <param name="resolution">The bucket size.</param>
    /// <returns>A query selecting each event's bucket key.</returns>
    internal static IQueryable<long> SqliteKeys(IQueryable<EventEntry> events, HistogramResolution resolution)
    {
        if (resolution == HistogramResolution.Month)
        {
            return events.Select(entry => (SqliteOccurred.UtcYear(entry.Occurred) * 12L) + SqliteOccurred.UtcMonth(entry.Occurred) - 1);
        }

        var size = SecondsPerBucket(resolution);
        return events.Select(entry => (SqliteOccurred.UnixSeconds(entry.Occurred) + SecondsFromYearOneToUnixEpoch) / EF.Constant(size));
    }

    /// <summary>
    /// Groups and counts events by bucket in the database.
    /// </summary>
    /// <typeparam name="TKey">The provider's bucket key type.</typeparam>
    /// <param name="keys">A query selecting one key per event.</param>
    /// <returns>A query selecting one count per bucket.</returns>
    internal static IQueryable<OccurredBucketCount<TKey>> Group<TKey>(IQueryable<TKey> keys) =>
        keys.GroupBy(key => key).Select(group => new OccurredBucketCount<TKey>(group.Key, group.LongCount()));

    /// <summary>
    /// Decodes an integer bucket key to its UTC start.
    /// </summary>
    /// <param name="key">The bucket key.</param>
    /// <param name="resolution">The bucket size used to compute the key.</param>
    /// <returns>The start of the bucket in UTC.</returns>
    internal static DateTimeOffset StartOf(long key, HistogramResolution resolution) => resolution == HistogramResolution.Month
        ? new DateTimeOffset((int)(key / 12), (int)(key % 12) + 1, 1, 0, 0, 0, TimeSpan.Zero)
        : new DateTimeOffset(key * SecondsPerBucket(resolution) * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    static long SecondsPerBucket(HistogramResolution resolution) => resolution switch
    {
        HistogramResolution.Minute => 60,
        HistogramResolution.Day => 86_400,
        HistogramResolution.Week => 604_800,
        _ => 3_600
    };
}
