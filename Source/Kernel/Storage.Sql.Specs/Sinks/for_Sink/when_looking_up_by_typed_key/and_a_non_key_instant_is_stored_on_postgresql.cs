// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_non_key_instant_is_stored_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_read_the_same_instant_as_utc()
    {
        await Arrange("Europe/Oslo");
        await Apply(At(Winter), 1, Set("at", At(Repeated)));

        var actual = (DateTime)(await Read(At(Winter), "at"))!;
        actual.ShouldEqual(At(Repeated));
        actual.Kind.ShouldEqual(DateTimeKind.Utc);
    }

    [Fact]
    public async Task should_reach_the_row_joined_on_the_instant()
    {
        await Arrange("Europe/Oslo");
        await Apply(At(Winter), 1, Set("at", At(Repeated)));

        await Apply(At(Winter), 2, JoinOn("at", At(Repeated), "count", 5));

        (await Read(At(Winter), "count")).ShouldEqual(5);
    }
}
