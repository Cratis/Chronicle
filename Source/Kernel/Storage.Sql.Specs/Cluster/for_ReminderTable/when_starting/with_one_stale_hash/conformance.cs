// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable.given;
using Cratis.Chronicle.Storage.Sql.Cluster.for_SqlMembershipTable.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable.when_starting.with_one_stale_hash;

[PerFactSpecificationLifecycle]
public abstract class conformance(MembershipHarness harness) : Specification
{
    static readonly GrainId _grain = GrainId.Create("observer", "grain-a");
    static readonly GrainId _otherGrain = GrainId.Create("observer", "Grain-A");
    readonly RecordingUpdates _updates = new();
    IReminderTable _table;

    [Fact] public void should_rewrite_only_the_stale_row() => _updates.AffectedRows.Sum().ShouldEqual(1);

    [Fact]
    public async Task should_find_both_reminders_of_the_grain()
    {
        var reminders = await _table.ReadRows(_grain);
        reminders.Reminders.Select(entry => entry.ReminderName).Order(StringComparer.Ordinal).ShouldEqual(["alert", "retry"]);
    }

    [Fact]
    public async Task should_not_return_a_grain_differing_only_in_case()
    {
        // Force a hash collision so that only the exact GrainId predicate can exclude the other grain.
        await using var context = harness.CreateContext();
        var id = ReminderEntryConverters.GetRowKey(_otherGrain, "other");
        var hash = _grain.GetUniformHashCode();
        await context.Reminders.Where(row => row.Id == id).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.GrainHash, hash));
        var reminders = await _table.ReadRows(_grain);
        reminders.Reminders.Select(entry => entry.GrainId).Distinct().Single().ShouldEqual(_grain);
    }

    async Task Establish()
    {
        await harness.Initialize(false);
        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(_ => Task.FromResult(new DbContextScope<ClusterDbContext>(harness.CreateContext(_updates), () => { })));
        _table = new ReminderTable(database);
        await _table.UpsertRow(CreateEntry(_grain, "retry"));
        await _table.UpsertRow(CreateEntry(_grain, "alert"));
        await _table.UpsertRow(CreateEntry(_otherGrain, "other"));

        await using var context = harness.CreateContext();
        var id = ReminderEntryConverters.GetRowKey(_grain, "retry");
        var staleHash = _grain.GetUniformHashCode() + 1;
        await context.Reminders.Where(row => row.Id == id).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.GrainHash, staleHash));
        _updates.AffectedRows.Clear();
    }

    async Task Because() => await _table.StartAsync(CancellationToken.None);

    async Task Destroy() => await harness.DisposeAsync();

    static ReminderEntry CreateEntry(GrainId grain, string name) => new()
    {
        GrainId = grain,
        ReminderName = name,
        StartAt = DateTime.UtcNow,
        Period = TimeSpan.FromMinutes(1)
    };
}
