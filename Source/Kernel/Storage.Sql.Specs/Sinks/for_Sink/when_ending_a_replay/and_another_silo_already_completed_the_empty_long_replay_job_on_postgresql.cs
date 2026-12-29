// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_another_silo_already_completed_the_empty_long_replay_job_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    Exception? _error;
    int? _live;
    bool _hasBackup;
    int _markerCount;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, count: null);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => secondSilo.EndReplay(SecondSiloReplay));
        _live = await LiveCount();
        var markers = await RecordedPromotions();
        _markerCount = markers.Length;
        _hasBackup = markers.Any(marker => marker.BackupTableName is not null);
    }

    [Fact] void should_finish_without_error() => _error.ShouldBeNull();
    [Fact] void should_leave_the_live_rows_unchanged() => _live.ShouldEqual(5);
    [Fact] void should_not_record_a_backup() => _hasBackup.ShouldBeFalse();
    [Fact] void should_leave_only_the_original_revert_and_job_markers() => _markerCount.ShouldEqual(2);
}
