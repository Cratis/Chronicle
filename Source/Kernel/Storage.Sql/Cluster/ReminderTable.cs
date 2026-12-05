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
                var dbContext = scope.DbContext;
                var reminders = await dbContext.Reminders.ToListAsync(token);
                var remindersWithStaleHash = reminders
                    .Select(reminder => (Reminder: reminder, GrainHash: ReminderEntryConverters.GetGrainHash(GrainId.Parse(reminder.GrainId))))
                    .Where(_ => _.Reminder.GrainHash != _.GrainHash);

                foreach (var (reminder, grainHash) in remindersWithStaleHash)
                {
                    reminder.GrainHash = grainHash;
                }

                // Recomputing the stable hash is idempotent, so an attempt that failed after saving is safe to repeat.
                return await dbContext.SaveChangesAsync(token);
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
                var dbContext = scope.DbContext;
                var reminders = await dbContext.Reminders
                    .WhereExact(dbContext, r => r.GrainId, grainId.ToString())
                    .ToListAsync(token);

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
                var dbContext = scope.DbContext;
                var query = begin < end
                    ? dbContext.Reminders.Where(r => r.GrainHash > begin && r.GrainHash <= end)
                    : dbContext.Reminders.Where(r => r.GrainHash > begin || r.GrainHash <= end);
                var reminders = await query.ToListAsync(token);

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
    /// Opens the cluster scope so a cancelled read also stops waiting for the built-in SQL storage to become
    /// reachable. Custom <see cref="IDatabase"/> implementations keep their own scope acquisition.
    /// </summary>
    /// <param name="cancellationToken">Cancels opening and preparing the built-in cluster database.</param>
    /// <returns>The cluster scope.</returns>
    Task<DbContextScope<ClusterDbContext>> Cluster(CancellationToken cancellationToken)
    {
        // Scope ownership transfers to the caller, which disposes it.
#pragma warning disable CA2000
        return database is Database sql ? sql.Cluster(cancellationToken) : database.Cluster();
#pragma warning restore CA2000
    }
}
