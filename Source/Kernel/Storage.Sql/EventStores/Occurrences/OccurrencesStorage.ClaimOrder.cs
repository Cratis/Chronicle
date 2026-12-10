// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using Cratis.Chronicle.Storage.Occurrences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;

public partial class OccurrencesStorage<TContext>
{
    const int ClaimOrderBackfillBatchSize = 500;

    static Task<List<OccurrenceEntry>> ReadClaimWindow(TContext context, string triggerHash, long now, (int Max, int MaxInFlight) limits)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        var entity = context.Model.FindEntityType(typeof(OccurrenceEntry))!;
        var sqlServer = context.Database.IsSqlServer();
        var table = sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());

        // Existing SQL Server databases may not have READ_COMMITTED_SNAPSHOT enabled. Keep the
        // claim inputs stable in that case without changing the transaction's isolation level.
        var source = sqlServer ? $"{table} WITH (HOLDLOCK)" : table;
        var trigger = sql.DelimitIdentifier(nameof(OccurrenceEntry.Trigger));
        var state = sql.DelimitIdentifier(nameof(OccurrenceEntry.State));
        var order = sql.DelimitIdentifier(nameof(OccurrenceEntry.ClaimOrder));
        var nextAttempt = sql.DelimitIdentifier(nameof(OccurrenceEntry.NextAttempt));
        var leased = $"{trigger} = {{0}} AND {state} = {{1}}";
        var pending = $"{trigger} = {{0}} AND {state} = {{2}} AND ({nextAttempt} IS NULL OR {nextAttempt} <= {{3}})";
        var orderedPending = $"{pending} AND {order} IS NOT NULL";
        const string offset = "(SELECT CASE WHEN slots > 0 THEN slots - 1 ELSE 0 END FROM claim_window)";
        var nth = sqlServer ? $"OFFSET {offset} ROWS FETCH NEXT 1 ROWS ONLY" : $"LIMIT 1 OFFSET {offset}";

        // Fail can move a lease to Pending without taking the claim fence. Count the leases, find the
        // cutoff, and read both sets in one statement. Include any Pending row that appeared after the
        // backfill with no order: Select computes its order and breaks ties by original ID, not SQL hash.
        var statement = $"WITH lease_count AS (SELECT COUNT(*) AS leased FROM {source} WHERE {leased}), " +
            "claim_window AS (SELECT CASE WHEN {4} <= 0 OR {5} <= leased THEN 0 " +
            "WHEN {4} < {5} - leased THEN {4} ELSE {5} - leased END AS slots FROM lease_count) " +
            $"SELECT * FROM {source} WHERE {leased} UNION ALL " +
            $"SELECT * FROM {source} WHERE {pending} AND {order} IS NULL AND (SELECT slots FROM claim_window) > 0 UNION ALL " +
            $"SELECT * FROM {source} WHERE {orderedPending} AND (SELECT slots FROM claim_window) > 0 " +
            $"AND {order} <= COALESCE((SELECT {order} FROM {source} WHERE {orderedPending} ORDER BY {order} {nth}), {{6}})";
        return context.Set<OccurrenceEntry>()
            .FromSql(FormattableStringFactory.Create(statement, triggerHash, (int)OccurrenceState.Leased, (int)OccurrenceState.Pending, now, limits.Max, limits.MaxInFlight, long.MaxValue))
            .AsNoTracking().ToListAsync();
    }

    async Task BackfillClaimOrder(string triggerHash)
    {
        await using var scope = await open();
        var entries = scope.DbContext.Set<OccurrenceEntry>();
        int count;
        do
        {
            var batch = await entries.Where(row => row.Trigger == triggerHash && row.ClaimOrder == null &&
                    (row.State == OccurrenceState.Pending || row.State == OccurrenceState.Leased))
                .Select(row => new { row.Id, row.Data }).Take(ClaimOrderBackfillBatchSize).ToListAsync();
            count = batch.Count;
            foreach (var row in batch)
            {
                var ticks = OccurrenceClaimSelection.OrderOf(JsonSerializer.Deserialize<Occurrence>(row.Data)!).UtcTicks;
                await entries.Where(entry => entry.Id == row.Id && entry.ClaimOrder == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.ClaimOrder, ticks));
            }
        }
        while (count == ClaimOrderBackfillBatchSize);
    }
}
