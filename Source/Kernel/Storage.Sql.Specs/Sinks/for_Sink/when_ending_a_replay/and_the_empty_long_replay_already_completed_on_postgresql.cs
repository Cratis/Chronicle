// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_empty_long_replay_already_completed_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    Exception? _error;
    int? _live;
    int? _otherCount;
    string?[] _backupsBeforeRemoval;
    string?[] _backupsAfterRemoval;

    protected override int Length => 60;

    async Task Establish()
    {
        await Write(5);
        await WriteToOtherLiveTable(register: false);
        await _sink.BeginReplay(FirstReplay);
        await _sink.EndReplay(FirstReplay);
    }

    async Task Because()
    {
        var restarted = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => restarted.EndReplay(FirstReplay));
        _backupsBeforeRemoval = await RecordedBackups();

        await restarted.Remove(FirstBackup);
        _backupsAfterRemoval = await RecordedBackups();
        _live = await LiveCount();
        _otherCount = await OtherLiveCount();
    }

    [Fact] void should_finish_without_error() => _error.ShouldBeNull();
    [Fact] void should_record_completion_without_a_backup() => _backupsBeforeRemoval.ShouldEqual([null]);
    [Fact] void should_delete_the_marker_when_pruning() => _backupsAfterRemoval.ShouldBeEmpty();
    [Fact] void should_leave_the_live_rows_unchanged() => _live.ShouldEqual(5);
    [Fact] void should_not_drop_the_table_at_the_truncated_name_when_pruning() => _otherCount.ShouldEqual(7);

    async Task<string?[]> RecordedBackups()
    {
        await using var context = OpenInspectionContext();
        return await context.ReplayPromotions.Where(promotion => promotion.RevertContainerName == FirstBackup)
            .Select(promotion => promotion.BackupTableName).ToArrayAsync();
    }
}
