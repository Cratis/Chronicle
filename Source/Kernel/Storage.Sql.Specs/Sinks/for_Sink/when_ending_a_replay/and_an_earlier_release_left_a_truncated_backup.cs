// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

public abstract class and_an_earlier_release_left_a_truncated_backup(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _live;
    int? _earlierBackup;
    int? _newBackupAfterRemoval;
    bool _earlierBackupExistsAfterRemoval;

    protected override int Length => 55;

    protected abstract bool HasCompletionMarker { get; }

    // PostgreSQL truncated the logical backup name, so another replay of the same day has the same plain truncation.
    string EarlierBackupTable => FirstBackup[..63];

    async Task Establish()
    {
        await Write(5);

        // Removing a container that was never there creates the marker table without touching any backup.
        await _sink.Remove($"{Container}-absent");

        await using var context = OpenInspectionContext();
#pragma warning disable EF1002 // Specification-owned identifiers.
        await context.Database.ExecuteSqlRawAsync($"CREATE TABLE \"{EarlierBackupTable}\" (LIKE \"{Container}\" INCLUDING DEFAULTS)");
        await context.Database.ExecuteSqlRawAsync($"INSERT INTO \"{EarlierBackupTable}\" SELECT * FROM \"{Container}\"");
        await context.Database.ExecuteSqlRawAsync($"UPDATE \"{EarlierBackupTable}\" SET count = 99");
#pragma warning restore EF1002
        if (HasCompletionMarker)
        {
            context.ReplayPromotions.Add(new ReplayPromotion(ReplayPromotion.IdentifierFor(Container, FirstBackup), Container, FirstBackup, EarlierBackupTable));
            await context.SaveChangesAsync();
        }
    }

    async Task Because()
    {
        await Replay(1, SecondBackup);
        _live = await LiveCount();
        _earlierBackup = await StoredCount(EarlierBackupTable);

        await _sink.Remove(FirstBackup);
        _earlierBackupExistsAfterRemoval = await TableExists(EarlierBackupTable);
        _newBackupAfterRemoval = await CountInBackup(SecondBackup);
    }

    [Fact] void should_publish_the_new_replay() => _live.ShouldEqual(1);
    [Fact] void should_leave_the_earlier_backup_untouched() => _earlierBackup.ShouldEqual(99);
    [Fact] void should_drop_the_earlier_backup_when_it_is_removed() => _earlierBackupExistsAfterRemoval.ShouldBeFalse();
    [Fact] void should_keep_the_new_backup() => _newBackupAfterRemoval.ShouldEqual(5);
}
