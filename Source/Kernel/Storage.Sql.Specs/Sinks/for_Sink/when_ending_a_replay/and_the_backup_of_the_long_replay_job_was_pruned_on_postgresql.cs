// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_backup_of_the_long_replay_job_was_pruned_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    Exception? _error;
    string _backupTable;
    bool _backupExists;
    int? _live;
    string[] _remainingMarkers;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, 2);
        _backupTable = (await BackupTableOf(FirstBackup))!;
        await _sink.Remove(FirstBackup);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => secondSilo.EndReplay(SecondSiloReplay));
        _live = await LiveCount();
        _backupExists = await TableExists(_backupTable);
        _remainingMarkers = (await RecordedPromotions()).Select(marker => marker.RevertContainerName).ToArray();
    }

    [Fact] void should_finish_without_error() => _error.ShouldBeNull();
    [Fact] void should_keep_the_promoted_rows() => _live.ShouldEqual(2);
    [Fact] void should_not_restore_the_pruned_backup() => _backupExists.ShouldBeFalse();
    [Fact] void should_leave_the_revert_marker_pruned() => _remainingMarkers.ShouldNotContain(FirstBackup);
    [Fact] void should_keep_the_job_marker() => _remainingMarkers.Length.ShouldEqual(1);
}
