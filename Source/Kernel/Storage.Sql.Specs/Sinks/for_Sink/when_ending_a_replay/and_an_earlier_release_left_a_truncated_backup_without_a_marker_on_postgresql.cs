// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_an_earlier_release_left_a_truncated_backup_without_a_marker_on_postgresql(PostgreSqlFixture fixture) : and_an_earlier_release_left_a_truncated_backup(fixture)
{
    protected override bool HasCompletionMarker => false;

    [Fact] void should_publish_the_new_replay() => _live.ShouldEqual(1);
    [Fact] void should_move_the_earlier_backup_away_from_its_name() => _underEarlierName.ShouldBeNull();
    [Fact] void should_keep_the_earlier_backup_under_a_recovery_name_after_removing_the_old_name() => _recoveredCounts.ShouldContainOnly(99);
    [Fact] void should_keep_the_new_backup() => _newBackupAfterRemoval.ShouldEqual(5);
}
