// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_only_the_second_silos_revert_name_reaches_another_table_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    bool _claimedForEarlierRelease;
    int? _other;
    string? _secondBackup;

    async Task Establish()
    {
        await Write(5);
        await WriteToOtherLiveTable(register: true);
        var earlierRevertName = $"{Container}-19990607110000-11111111";
        await Promote(FirstSiloReplay with { RevertContainerName = earlierRevertName }, 2);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        await secondSilo.EndReplay(SecondSiloReplay);
        _claimedForEarlierRelease = await ClaimedInEarlierRelease(SecondBackup);
        _other = await OtherLiveCount();
        _secondBackup = await BackupTableOf(SecondBackup);
    }

    [Fact] void should_protect_the_table_the_second_revert_name_reaches() => _claimedForEarlierRelease.ShouldBeTrue();
    [Fact] void should_keep_the_other_tables_rows() => _other.ShouldEqual(7);
    [Fact] void should_not_promote_the_same_job_again() => _secondBackup.ShouldBeNull();
}
