// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_an_earlier_release_left_a_truncated_backup_with_a_marker_on_postgresql(PostgreSqlFixture fixture) : and_an_earlier_release_left_a_truncated_backup(fixture)
{
    protected override bool HasCompletionMarker => true;

    [Fact] void should_publish_the_new_replay() => _live.ShouldEqual(1);
    [Fact] void should_leave_the_earlier_backup_untouched() => _underEarlierName.ShouldEqual(99);
    [Fact] void should_keep_the_earlier_backups_marker_on_its_table() => _earlierBackupMarkerTable.ShouldEqual(EarlierBackupTable);
    [Fact] void should_drop_the_earlier_backup_when_it_is_removed() => _earlierNameExistsAfterRemoval.ShouldBeFalse();
    [Fact] void should_keep_the_new_backup() => _newBackupAfterRemoval.ShouldEqual(5);
}
