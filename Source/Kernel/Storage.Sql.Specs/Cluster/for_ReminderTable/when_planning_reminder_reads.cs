// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable;

public class when_planning_reminder_reads : given.a_reminder_table
{
    (GrainId Grain, uint Hash)[] _grains;
    string[] _boundedRangePlan;
    string[] _wrappingRangePlan;
    string[] _grainLookupPlan;

    async Task Establish()
    {
        _grains = new[] { "first", "second", "third" }
            .Select(key => GrainId.Create("observer", key))
            .Select(grain => (Grain: grain, Hash: grain.GetUniformHashCode()))
            .OrderBy(entry => entry.Hash)
            .ToArray();
        foreach (var (grain, _) in _grains)
        {
            await _table.UpsertRow(CreateEntry(grain));
        }
    }

    async Task Because()
    {
        await using var context = CreateContext();
        var begin = _grains[0].Hash;
        var end = _grains[1].Hash;
        _boundedRangePlan = await FindIndexSearches(ReminderTable.InRange(context, begin, end));
        _wrappingRangePlan = await FindIndexSearches(ReminderTable.InRange(context, end, begin));
        _grainLookupPlan = await FindIndexSearches(ReminderTable.ForGrain(context, _grains[0].Grain));
    }

    [Fact] void should_use_the_hash_index_for_the_bounded_range() => _boundedRangePlan.Length.ShouldEqual(1);
    [Fact] void should_use_the_hash_index_for_both_wrapping_branches() => _wrappingRangePlan.Length.ShouldEqual(2);
    [Fact] void should_use_the_hash_index_for_the_grain_lookup() => _grainLookupPlan.Length.ShouldEqual(1);

    static async Task<string[]> FindIndexSearches(IQueryable<Reminder> query)
    {
        await using var command = query.CreateDbCommand();
#pragma warning disable CA2100 // Prefix the EF-generated command without changing its parameters.
        command.CommandText = "EXPLAIN QUERY PLAN " + command.CommandText;
#pragma warning restore CA2100
        await using var reader = await command.ExecuteReaderAsync();
        var details = new List<string>();
        while (await reader.ReadAsync())
        {
            details.Add(reader.GetString(reader.GetOrdinal("detail")));
        }

        return details.Where(detail => detail.Contains("USING INDEX IX_Reminders_GrainHash", StringComparison.Ordinal)).ToArray();
    }
}
