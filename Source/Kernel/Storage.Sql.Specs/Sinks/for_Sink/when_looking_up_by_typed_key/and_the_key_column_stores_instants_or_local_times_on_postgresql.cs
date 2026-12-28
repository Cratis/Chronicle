// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_key_column_stores_instants_or_local_times_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData("Etc/UTC", "timestamptz")]
    [InlineData("Europe/Oslo", "timestamptz")]
    [InlineData("Etc/UTC", "timestamp")]
    [InlineData("Europe/Oslo", "timestamp")]
    public async Task should_change_only_the_matching_row_when_joining(string zone, string columnType)
    {
        await ArrangeKeys(zone, columnType);

        await Apply(At(Summer), 3, Join("count", 5));

        (await Stored()).ShouldEqual("1:other:1;5:G:1");
    }

    [Theory]
    [InlineData("Etc/UTC", "timestamptz")]
    [InlineData("Europe/Oslo", "timestamptz")]
    [InlineData("Etc/UTC", "timestamp")]
    [InlineData("Europe/Oslo", "timestamp")]
    public async Task should_remove_the_child_only_from_the_matching_row(string zone, string columnType)
    {
        await ArrangeKeys(zone, columnType);

        await Apply(At(Summer), 3, RemoveChild("c1"));

        (await Stored()).ShouldEqual("1:other:1;2:G:0");
    }

    async Task ArrangeKeys(string zone, string columnType)
    {
        await Arrange(zone);
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("joinId", "other"), Set("count", 1), AddChild("c2"));
        await Apply(At(Summer), 2, Set("joinId", "G"), Set("count", 2), AddChild("c1"));
        if (columnType == "timestamptz")
        {
            await Execute("ALTER TABLE time_keys ALTER COLUMN id TYPE timestamptz USING id AT TIME ZONE current_setting('TimeZone')");
        }
    }
}
