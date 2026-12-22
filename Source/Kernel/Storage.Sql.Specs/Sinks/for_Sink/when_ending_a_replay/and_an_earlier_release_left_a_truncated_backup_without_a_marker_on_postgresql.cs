// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_an_earlier_release_left_a_truncated_backup_without_a_marker_on_postgresql(PostgreSqlFixture fixture) : and_an_earlier_release_left_a_truncated_backup(fixture)
{
    protected override bool HasCompletionMarker => false;
}
