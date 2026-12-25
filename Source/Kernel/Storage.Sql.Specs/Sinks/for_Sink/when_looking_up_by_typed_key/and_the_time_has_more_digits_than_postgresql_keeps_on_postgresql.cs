// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_time_has_more_digits_than_postgresql_keeps_on_postgresql(PostgreSqlFixture fixture) : a_sink_with_a_typed_key<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness() => new() { Fixture = fixture };

    [Theory]
    [InlineData(SinkWriteMode.Always)]
    [InlineData(SinkWriteMode.GuardedUpsert)]
    [InlineData(SinkWriteMode.ExactlyOnce)]
    public async Task should_find_and_update_the_one_row_by_the_key_that_wrote_it(SinkWriteMode mode)
    {
        var key = new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1234569));
        Arrange(TypedKeys.For("time").Schema);

        await Write(key, 1, 1, mode);
        await Write(key, 2, 2, mode);

        (await Count(key)).ShouldEqual(2);
        (await Rows()).ShouldEqual(1);
    }

    [Fact]
    public async Task should_treat_keys_less_than_a_microsecond_apart_as_one_instance()
    {
        var first = new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1234561));
        var second = first.Add(TimeSpan.FromTicks(8));
        Arrange(TypedKeys.For("time").Schema);

        await Write(first, 1);
        await Write(second, 2, 2);

        (await Count(first)).ShouldEqual(2);
        (await Rows()).ShouldEqual(1);
    }
}
