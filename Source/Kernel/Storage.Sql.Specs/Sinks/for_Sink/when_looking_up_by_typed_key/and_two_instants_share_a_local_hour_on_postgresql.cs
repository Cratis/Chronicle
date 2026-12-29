// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_two_instants_share_a_local_hour_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData(SinkWriteMode.Always)]
    [InlineData(SinkWriteMode.GuardedUpsert)]
    public async Task should_find_update_and_remove_each_instance_independently(SinkWriteMode mode)
    {
        await Arrange("Europe/Oslo");
        var first = At(Repeated);
        var second = first.AddHours(1);
        await Apply(first, 1, mode, Set("count", 1));
        await Apply(second, 2, mode, Set("count", 2));

        (await Read(first, "count")).ShouldEqual(1);
        (await Read(second, "count")).ShouldEqual(2);
        await Apply(first, 3, mode, Set("count", 3));
        await Apply(second, 4, mode, Set("count", 4));

        (await Read(first, "count")).ShouldEqual(3);
        (await Read(second, "count")).ShouldEqual(4);
        await _sink.ReplaceIsolated(KeyFor(first), null, 5);
        (await _sink.FindOrDefault(KeyFor(first))).ShouldBeNull();
        (await Read(second, "count")).ShouldEqual(4);
        await _sink.ReplaceIsolated(KeyFor(second), null, 6);
        (await _sink.FindOrDefault(KeyFor(second))).ShouldBeNull();
    }
}
