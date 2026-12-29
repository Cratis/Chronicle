// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_legacy_time_key_table_is_replayed_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_accept_a_previously_refused_key_after_replay()
    {
        await Arrange("Europe/Oslo");
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("count", 1));
        (await Read(At(Winter), "count")).ShouldEqual(1);
        (await Catch.Exception(() => Apply(At(Repeated), 2, Set("count", 2)))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();

        var replay = new ReplayContext(new ReadModelType("time-keys", ReadModelGeneration.First), "time_keys", "time_keys-revert", DateTimeOffset.UtcNow);
        await _sink.BeginReplay(replay);
        await Apply(At(Winter), 1, Set("count", 3));
        await _sink.EndReplay(replay);
        await Apply(At(Repeated), 2, Set("count", 4));

        (await Read(At(Winter), "count")).ShouldEqual(3);
        (await Read(At(Repeated), "count")).ShouldEqual(4);
    }
}
