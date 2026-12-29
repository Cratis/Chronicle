// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

public abstract class and_two_replays_of_a_long_container_name_follow_each_other(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    int? _live;
    int? _firstBackup;
    int? _secondBackup;
    string? _firstBackupTable;
    string? _secondBackupTable;
    bool _firstClaimed;
    bool _secondClaimed;
    int _claimCount;

    protected abstract bool TruncatesToLiveTable { get; }

    Task Establish() => Write(5);

    async Task Because()
    {
        await Replay(1, FirstBackup);
        _firstClaimed = await ClaimedInEarlierRelease(FirstBackup);
        await Replay(2, SecondBackup);
        _secondClaimed = await ClaimedInEarlierRelease(SecondBackup);
        _claimCount = await TableClaimCount();

        _live = await LiveCount();
        _firstBackup = await CountInBackup(FirstBackup);
        _secondBackup = await CountInBackup(SecondBackup);
        _firstBackupTable = await BackupTableOf(FirstBackup);
        _secondBackupTable = await BackupTableOf(SecondBackup);
    }

    [Fact] public void should_protect_the_live_table_if_the_first_revert_name_reaches_it() => _firstClaimed.ShouldEqual(TruncatesToLiveTable);
    [Fact] public void should_protect_the_live_table_if_the_second_revert_name_reaches_it() => _secondClaimed.ShouldEqual(TruncatesToLiveTable);
    [Fact] public void should_not_duplicate_the_claim_on_the_second_replay() => _claimCount.ShouldEqual(TruncatesToLiveTable ? 1 : 0);
    [Fact] public void should_hold_what_the_second_replay_produced() => _live.ShouldEqual(2);
    [Fact] public void should_keep_the_state_from_before_the_first_replay() => _firstBackup.ShouldEqual(5);
    [Fact] public void should_keep_the_state_from_before_the_second_replay() => _secondBackup.ShouldEqual(1);
    [Fact] public void should_keep_the_backups_in_different_tables() => _firstBackupTable.ShouldNotEqual(_secondBackupTable);
    [Fact] public void should_name_the_first_backup_table_within_the_identifier_limit() => (Encoding.UTF8.GetByteCount(_firstBackupTable!) <= 63).ShouldBeTrue();
    [Fact] public void should_name_the_second_backup_table_within_the_identifier_limit() => (Encoding.UTF8.GetByteCount(_secondBackupTable!) <= 63).ShouldBeTrue();
}
