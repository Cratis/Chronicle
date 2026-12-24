// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

public abstract class and_the_first_of_two_backups_of_a_long_container_name_is_removed(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _live;
    int? _firstBackupBeforeRemoval;
    int? _secondBackup;
    bool _firstBackupExists;

    async Task Establish()
    {
        await Write(5);
        await Replay(1, FirstBackup);
        await Replay(2, SecondBackup);
    }

    async Task Because()
    {
        _firstBackupBeforeRemoval = await CountInBackup(FirstBackup);
        var firstBackupTable = await BackupTableOf(FirstBackup);

        await _sink.Remove(FirstBackup);

        _firstBackupExists = firstBackupTable is not null && await TableExists(firstBackupTable);
        _secondBackup = await CountInBackup(SecondBackup);
        _live = await LiveCount();
    }

    [Fact] public void should_have_had_the_first_backup() => _firstBackupBeforeRemoval.ShouldEqual(5);
    [Fact] public void should_drop_the_first_backup() => _firstBackupExists.ShouldBeFalse();
    [Fact] public void should_keep_the_second_backup() => _secondBackup.ShouldEqual(1);
    [Fact] public void should_keep_the_live_documents() => _live.ShouldEqual(2);
}
