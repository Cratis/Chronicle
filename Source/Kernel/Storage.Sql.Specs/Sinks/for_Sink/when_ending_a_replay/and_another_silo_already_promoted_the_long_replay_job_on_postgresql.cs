// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_another_silo_already_promoted_the_long_replay_job_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    Exception? _error;
    int? _live;
    int? _backup;
    int _markerCount;
    string? _secondBackup;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, 2);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => secondSilo.EndReplay(SecondSiloReplay));
        _live = await LiveCount();
        _backup = await CountInBackup(FirstBackup);
        _secondBackup = await BackupTableOf(SecondBackup);
        _markerCount = (await RecordedPromotions()).Length;
    }

    [Fact] void should_finish_without_error() => _error.ShouldBeNull();
    [Fact] void should_keep_the_promoted_rows() => _live.ShouldEqual(2);
    [Fact] void should_keep_the_first_silos_backup() => _backup.ShouldEqual(5);
    [Fact] void should_not_create_a_backup_for_the_second_silo() => _secondBackup.ShouldBeNull();
    [Fact] void should_leave_only_the_original_backup_and_job_markers() => _markerCount.ShouldEqual(2);
}
