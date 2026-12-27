// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_time_zone_is_unknown_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData("direct")]
    [InlineData("join")]
    [InlineData("child-removal")]
    public async Task should_name_the_read_model_and_zone_and_leave_legacy_rows_unchanged(string operation)
    {
        await Arrange("UTC");
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("joinId", "G"), AddChild("c1"));
        await SetDatabaseTimeZone("XYZ3");
        Change change = operation switch
        {
            "join" => Join("count", 2),
            "child-removal" => RemoveChild("c1"),
            _ => Set("count", 2)
        };

        var error = (await Catch.Exception(() => Apply(At(Winter), 2, change)))!;

        error.ShouldNotBeNull();
        error.GetType().Name.ShouldEqual("DateTimeKeyInUnknownTimeZone");
        error.Message.ShouldContain("time-keys");
        error.Message.ShouldContain("XYZ3");
        (await Stored()).ShouldEqual("0:G:1");
    }

    [Fact]
    public async Task should_find_and_change_rows_in_a_new_table()
    {
        await Arrange("XYZ3");
        await Apply(At(Winter), 1, Set("joinId", "G"), AddChild("c1"));

        await Apply(At(Winter), 2, Join("count", 2));
        await Apply(At(Winter), 3, RemoveChild("c1"));

        (await Read(At(Winter), "count")).ShouldEqual(2);
        (await Stored()).ShouldEqual("2:G:0");
    }
}
