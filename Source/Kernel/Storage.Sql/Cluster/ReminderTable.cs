// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster;

/// <summary>
/// Represents an implementation of the reminder table for Orleans.
/// </summary>
/// <remarks>
/// Uses the migration-aware cluster scope so reminder access during re-bootstrap recreates the schema
/// after a development reset, just like the other cluster storage operations.
/// Reads retry transient connection failures within a bounded deadline: Orleans' reminder service waits a full
/// refresh period (five minutes by default) after a failed initial load, which would leave a starting silo not ready
/// long after a short storage outage has ended. Writes are not retried, because they are conditional on an ETag.
/// </remarks>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class ReminderTable(IDatabase database) : IReminderTable
{
    /// <inheritdoc/>
    /// <remarks>
    /// Reminders written by earlier versions were stored under a hash that is randomized per process, which range
    /// reads can never match. Store them under the stable hash before the reminder service starts reading ranges.
    /// </remarks>
    public Task StartAsync(CancellationToken cancellationToken = default) =>
        SqlConnectionOpenRetry.Read(
            async token =>
            {
                token.ThrowIfCancellationRequested();
                await using var scope = await Cluster(token);
                return await RepairStaleHashes(scope.DbContext, token);
            },
            cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public Task<ReminderEntry?> ReadRow(GrainId grainId, string reminderName) => ReadRow(grainId, reminderName, CancellationToken.None);

    /// <inheritdoc/>
    public Task<ReminderEntry?> ReadRow(GrainId grainId, string reminderName, CancellationToken cancellationToken) =>
        SqlConnectionOpenRetry.Read(
            async token =>
            {
                await using var scope = await Cluster(token);
                var reminder = await FindReminder(scope.DbContext, grainId, reminderName, token);
                return reminder?.ToOrleans();
            },
            cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public Task<ReminderTableData> ReadRows(GrainId grainId) => ReadRows(grainId, CancellationToken.None);

    /// <inheritdoc/>
    public Task<ReminderTableData> ReadRows(GrainId grainId, CancellationToken cancellationToken) =>
        SqlConnectionOpenRetry.Read(
            async token =>
            {
                await using var scope = await Cluster(token);
                var reminders = await ForGrain(scope.DbContext, grainId).ToListAsync(token);

                return new ReminderTableData(reminders.Select(r => r.ToOrleans()));
            },
            cancellationToken: cancellationToken);

    /// <inheritdoc/>
    /// <remarks>
    /// The range is exclusive of <paramref name="begin"/> and inclusive of <paramref name="end"/>. When
    /// <paramref name="begin"/> is greater than or equal to <paramref name="end"/> the range wraps around the ring,
    /// so a range where both are equal covers every reminder.
    /// </remarks>
    public Task<ReminderTableData> ReadRows(uint begin, uint end) => ReadRows(begin, end, CancellationToken.None);

    /// <inheritdoc/>
    public Task<ReminderTableData> ReadRows(uint begin, uint end, CancellationToken cancellationToken) =>
        SqlConnectionOpenRetry.Read(
            async token =>
            {
                await using var scope = await Cluster(token);
                var reminders = await InRange(scope.DbContext, begin, end).ToListAsync(token);

                return new ReminderTableData(reminders.Select(r => r.ToOrleans()));
            },
            cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> RemoveRow(GrainId grainId, string reminderName, string eTag)
    {
        await using var scope = await database.Cluster();
        var dbContext = scope.DbContext;
        var key = ReminderEntryConverters.GetRowKey(grainId, reminderName);
        if (await dbContext.Reminders.Where(r => r.Id == key && r.ETag == eTag).ExecuteDeleteAsync() == 1)
        {
            return true;
        }

        var legacyKey = ReminderEntryConverters.GetLegacyRowKey(grainId, reminderName);
        return key != legacyKey && await dbContext.Reminders
            .Where(r => r.Id == legacyKey && r.ETag == eTag)
            .WhereExact(dbContext, r => r.GrainId, grainId.ToString())
            .WhereExact(dbContext, r => r.ReminderName, reminderName)
            .ExecuteDeleteAsync() == 1;
    }

    /// <inheritdoc/>
    public async Task TestOnlyClearTable()
    {
        await using var scope = await database.Cluster();
        var dbContext = scope.DbContext;
        dbContext.Reminders.RemoveRange(dbContext.Reminders);
        await dbContext.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public async Task<string?> UpsertRow(ReminderEntry entry)
    {
        await using var scope = await database.Cluster();
        var dbContext = scope.DbContext;
        var entity = entry.ToSql();
        var existing = await FindReminder(dbContext, entry.GrainId, entry.ReminderName);
        if (existing is not null)
        {
            // Retain readable legacy rows rather than duplicating them under the bounded key. No schema
            // migration is necessary; only new oversized composite identities use a hash.
            entity.Id = existing.Id;
        }
        await dbContext.Reminders.Upsert(entity);
        return entity.ETag;
    }

    /// <summary>
    /// Queries the half-open ring range from just after <paramref name="begin"/> through <paramref name="end"/>.
    /// </summary>
    /// <param name="dbContext">The cluster database context.</param>
    /// <param name="begin">The exclusive lower bound.</param>
    /// <param name="end">The inclusive upper bound.</param>
    /// <returns>The reminders in the ring range.</returns>
    internal static IQueryable<Reminder> InRange(ClusterDbContext dbContext, uint begin, uint end) => begin < end
        ? dbContext.Reminders.Where(r => r.GrainHash > begin && r.GrainHash <= end)
        : dbContext.Reminders.Where(r => r.GrainHash > begin).Concat(dbContext.Reminders.Where(r => r.GrainHash <= end));

    /// <summary>
    /// Queries a grain's reminders by hash while excluding other grains that share that hash.
    /// </summary>
    /// <param name="dbContext">The cluster database context.</param>
    /// <param name="grainId">The exact grain identifier.</param>
    /// <returns>The reminders for the grain.</returns>
    internal static IQueryable<Reminder> ForGrain(ClusterDbContext dbContext, GrainId grainId)
    {
        var grainHash = ReminderEntryConverters.GetGrainHash(grainId);
        return dbContext.Reminders.Where(r => r.GrainHash == grainHash).WhereExact(dbContext, r => r.GrainId, grainId.ToString());
    }

    static async Task<int> RepairStaleHashes(ClusterDbContext dbContext, CancellationToken cancellationToken)
    {
        var staleHashes = await FindStaleHashes(dbContext, cancellationToken);

        // Recomputing the stable hash is idempotent, so an attempt that failed after saving is safe to repeat.
        var updated = 0;
        foreach (var group in staleHashes.GroupBy(row => row.GrainHash, row => row.Id))
        {
            var grainHash = group.Key;
            foreach (var ids in group.Chunk(500))
            {
                updated += await dbContext.Reminders
                    .Where(r => ids.Contains(r.Id) && r.GrainHash != grainHash)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.GrainHash, grainHash), cancellationToken);
            }
        }

        return updated;
    }

    static async Task<List<(string Id, uint GrainHash)>> FindStaleHashes(ClusterDbContext dbContext, CancellationToken cancellationToken)
    {
        var staleHashes = new List<(string Id, uint GrainHash)>();
        var rows = dbContext.Reminders.AsNoTracking().Select(r => new { r.Id, r.GrainId, r.GrainHash });
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            var grainHash = ReminderEntryConverters.GetGrainHash(GrainId.Parse(row.GrainId));
            if (row.GrainHash != grainHash)
            {
                staleHashes.Add((row.Id, grainHash));
            }
        }

        return staleHashes;
    }

    static async Task<Reminder?> FindReminder(ClusterDbContext dbContext, GrainId grainId, string reminderName, CancellationToken cancellationToken = default)
    {
        var key = ReminderEntryConverters.GetRowKey(grainId, reminderName);
        var reminder = await dbContext.Reminders.FindAsync([key], cancellationToken);
        var legacyKey = ReminderEntryConverters.GetLegacyRowKey(grainId, reminderName);
        if (reminder is null && key != legacyKey)
        {
            reminder = await dbContext.Reminders.FindAsync([legacyKey], cancellationToken);
            if (reminder is not null && (reminder.GrainId != grainId.ToString() || reminder.ReminderName != reminderName))
            {
                // The old delimiter-based key can belong to a different pair. Never adopt that row.
                return null;
            }
        }

        return reminder;
    }

    /// <summary>
    /// Prepares the built-in cluster scope without pre-opening so the read retries the open and query together.
    /// Custom <see cref="IDatabase"/> implementations keep their own scope acquisition.
    /// </summary>
    /// <param name="cancellationToken">Cancels preparing the built-in cluster database.</param>
    /// <returns>The cluster scope.</returns>
    Task<DbContextScope<ClusterDbContext>> Cluster(CancellationToken cancellationToken)
    {
        // Scope ownership transfers to the caller, which disposes it.
#pragma warning disable CA2000
        return database is Database sql ? sql.ClusterForRetriedRead(cancellationToken) : database.Cluster();
#pragma warning restore CA2000
    }
}
