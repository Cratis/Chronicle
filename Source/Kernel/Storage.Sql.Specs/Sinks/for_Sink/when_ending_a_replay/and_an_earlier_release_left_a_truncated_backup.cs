// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

public abstract class and_an_earlier_release_left_a_truncated_backup(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    protected int? _live;
    protected int? _underEarlierName;
    protected string? _earlierBackupMarkerTable;
    protected int[] _recoveredCounts;
    protected bool _earlierNameExistsAfterRemoval;
    protected int? _newBackupAfterRemoval;

    protected override int Length => 55;

    protected abstract bool HasCompletionMarker { get; }

    /// <summary>
    /// Gets the name PostgreSQL truncated the logical backup name to, which another replay of the same day shares.
    /// </summary>
    protected string EarlierBackupTable => FirstBackup[..63];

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
        _underEarlierName = await TableExists(EarlierBackupTable) ? await StoredCount(EarlierBackupTable) : null;
        _earlierBackupMarkerTable = await BackupTableOf(FirstBackup);

        await _sink.Remove(FirstBackup);
        _earlierNameExistsAfterRemoval = await TableExists(EarlierBackupTable);
        _recoveredCounts = await CountsInRecoveryTables();
        _newBackupAfterRemoval = await CountInBackup(SecondBackup);
    }

    async Task<int[]> CountsInRecoveryTables()
    {
        await using var context = OpenInspectionContext();
        var tables = await context.Database.SqlQuery<string>($"SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname = current_schema()")
            .Where(name => name.StartsWith("chronicle_replay_backup_"))
            .ToArrayAsync();
        var counts = new List<int>();
        foreach (var table in tables)
        {
            counts.Add((await StoredCount(table))!.Value);
        }

        return [.. counts];
    }
}
