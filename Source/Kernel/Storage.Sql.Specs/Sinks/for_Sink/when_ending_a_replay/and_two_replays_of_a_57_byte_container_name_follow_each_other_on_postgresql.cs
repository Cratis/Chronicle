// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_two_replays_of_a_57_byte_container_name_follow_each_other_on_postgresql(PostgreSqlFixture fixture) : and_two_replays_of_a_long_container_name_follow_each_other(fixture)
{
    protected override int Length => 57;

    protected override bool TruncatesToLiveTable => false;
}
