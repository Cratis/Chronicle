// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_a_later_long_replay_job_promotes_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    string? _earlierCompletionId;
    string[] _completionIds;
    int? _firstBackup;
    int? _secondBackup;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, 2);
        _earlierCompletionId = (await RecordedPromotions()).SingleOrDefault(marker => marker.BackupTableName is null)?.Id;
    }

    async Task Because()
    {
        await Promote(SecondSiloReplay with { ReplayJobId = Guid.NewGuid() }, 3);
        _completionIds = (await RecordedPromotions()).Where(marker => marker.BackupTableName is null).Select(marker => marker.Id).ToArray();
        _firstBackup = await CountInBackup(FirstBackup);
        _secondBackup = await CountInBackup(SecondBackup);
    }

    [Fact] void should_keep_only_one_job_marker() => _completionIds.Length.ShouldEqual(1);
    [Fact] void should_forget_the_previous_job_marker() => _completionIds.ShouldNotContain(_earlierCompletionId);
    [Fact] void should_keep_the_first_backup_until_pruned() => _firstBackup.ShouldEqual(5);
    [Fact] void should_record_the_new_backup() => _secondBackup.ShouldEqual(2);
}
