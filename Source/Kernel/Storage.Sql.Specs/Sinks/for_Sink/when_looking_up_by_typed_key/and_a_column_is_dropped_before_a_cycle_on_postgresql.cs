// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_column_is_dropped_before_a_cycle_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Fact]
    public async Task should_restore_the_column_and_commit_both_writes()
    {
        await Arrange("Europe/Oslo");
        await Apply(At(Winter), 1, Set("joinId", "G"));
        await Execute("ALTER TABLE time_keys DROP COLUMN amount");

        await Apply(At(Summer), 2, Join("count", 5) with { HasKeyedFrom = true }, Set("amount", 12.5m));

        (await Read(At(Winter), "count")).ShouldEqual(5);
        (await Read(At(Summer), "amount")).ShouldEqual(12.5m);
    }
}
