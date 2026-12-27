// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_key_is_infinite_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData("Europe/Oslo", true, false)]
    [InlineData("America/New_York", false, false)]
    [InlineData("Europe/Oslo", true, true)]
    public async Task should_update_the_row_reached_by_a_join(string zone, bool positiveInfinity, bool legacyTable)
    {
        await Arrange(zone);
        if (legacyTable)
        {
            await CreateLegacyTable();
        }

        var key = DateTime.SpecifyKind(positiveInfinity ? DateTime.MaxValue : DateTime.MinValue, DateTimeKind.Utc);
        await Apply(key, 1, Set("joinId", "G"), Set("count", 1));

        await Apply(key, 2, Join("count", 5));

        (await Stored()).ShouldEqual("5:G:0");
    }

    [Fact]
    public async Task should_return_the_unshifted_utc_parent_key_when_removing_a_child()
    {
        await Arrange("Europe/Oslo");
        var key = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
        await Apply(key, 1, Set("joinId", "G"), AddChild("c1"));
        var removal = RemoveChild("c1");

        var parent = (DateTime)(await _sink.FindKeysHoldingChild(removal)).Single().Value;
        parent.ShouldEqual(key);
        parent.Kind.ShouldEqual(DateTimeKind.Utc);
        await Apply(parent, 2, removal);

        (await Stored()).ShouldEqual("0:G:0");
    }
}
