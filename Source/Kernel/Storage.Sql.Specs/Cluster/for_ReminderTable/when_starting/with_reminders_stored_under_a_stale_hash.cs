// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable.when_starting;

public class with_reminders_stored_under_a_stale_hash : given.a_reminder_table
{
    GrainId _grainId;
    uint _grainHash;
    Reminder _storedReminder;
    ReminderTableData _rangeHoldingTheGrain;
    ReminderTableData _remindersOfTheGrain;
    string[] _updatedReminders;

    async Task Establish()
    {
        _grainId = GrainId.Create("observer", "some-observer");
        _grainHash = _grainId.GetUniformHashCode();
        await _table.UpsertRow(CreateEntry(_grainId));
        await _table.UpsertRow(CreateEntry(GrainId.Create("observer", "current-observer")));

        // Earlier versions stored a per-process hash that does not match the grain's position on the ring.
        await using var context = CreateContext();
        var grainId = _grainId.ToString();
        (await context.Reminders.SingleAsync(row => row.GrainId == grainId)).GrainHash = _grainHash + 1;
        await context.SaveChangesAsync();
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TABLE UpdatedReminders (Id TEXT);
            CREATE TRIGGER log_reminder_updates AFTER UPDATE ON Reminders
            BEGIN
                INSERT INTO UpdatedReminders VALUES (old.Id);
            END;
            """);
    }

    async Task Because()
    {
        await _table.StartAsync(CancellationToken.None);
        await using var context = CreateContext();
        var grainId = _grainId.ToString();
        _storedReminder = await context.Reminders.SingleAsync(row => row.GrainId == grainId);
        _rangeHoldingTheGrain = await _table.ReadRows(_grainHash - 1, _grainHash);
        _remindersOfTheGrain = await _table.ReadRows(_grainId);
        _updatedReminders = await context.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM UpdatedReminders").ToArrayAsync();
    }

    [Fact] void should_store_the_reminder_under_the_uniform_hash_of_the_grain() => _storedReminder.GrainHash.ShouldEqual(_grainHash);
    [Fact] void should_read_the_reminder_in_a_range_holding_the_grain() => _rangeHoldingTheGrain.Reminders.Single().GrainId.ShouldEqual(_grainId);
    [Fact] void should_rewrite_only_the_reminder_with_the_stale_hash() => _updatedReminders.Single().ShouldEqual(_storedReminder.Id);
    [Fact] void should_find_the_repaired_reminder_for_its_grain() => _remindersOfTheGrain.Reminders.Single().GrainId.ShouldEqual(_grainId);
}
