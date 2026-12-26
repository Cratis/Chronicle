// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_key_is_positive_infinity_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_update_the_row_reached_by_a_join()
    {
        await Arrange("Europe/Oslo");
        var key = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
        await Apply(key, 1, Set("joinId", "G"), Set("count", 1));

        await Apply(key, 2, Join("count", 5));

        (await Stored()).ShouldEqual("5:G:0");
    }
}
