// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_a_truncated_backup_name_belongs_to_another_read_model_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _live;
    int? _backup;
    int? _otherCount;
    bool _claimedForEarlierRelease;

    protected override int Length => 60;

    async Task Establish()
    {
        await Write(5);
        await WriteToOtherLiveTable(register: true);
    }

    async Task Because()
    {
        await Replay(2, FirstBackup);
        _live = await LiveCount();
        _backup = await CountInBackup(FirstBackup);
        _otherCount = await OtherLiveCount();
        _claimedForEarlierRelease = await ClaimedInEarlierRelease(FirstBackup);
    }

    [Fact] void should_protect_the_other_table_from_retention_after_rollback() => _claimedForEarlierRelease.ShouldBeTrue();
    [Fact] void should_keep_the_other_read_models_row() => _otherCount.ShouldEqual(7);
    [Fact] void should_promote_the_rebuilt_rows() => _live.ShouldEqual(2);
    [Fact] void should_keep_the_previous_live_rows_as_a_backup() => _backup.ShouldEqual(5);
}
