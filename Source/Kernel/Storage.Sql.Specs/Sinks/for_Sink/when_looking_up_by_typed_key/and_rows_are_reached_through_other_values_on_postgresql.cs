// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_rows_are_reached_through_other_values_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    static readonly PropertyPath _childId = "children.id";

    [Theory]
    [InlineData(Summer, "Europe/Oslo", false)]
    [InlineData(Winter, "Europe/Oslo", false)]
    [InlineData(Summer, "Etc/UTC", false)]
    [InlineData(Summer, "Europe/Oslo", true)]
    [InlineData(Summer, "Etc/UTC", true)]
    public async Task should_change_the_row_when_joining(string instant, string zone, bool legacyTable)
    {
        await ArrangeTable(zone, legacyTable);
        await Apply(At(instant), 1, Set("joinId", "G"), AddChild("c1"));

        await Apply(At(instant), 2, Join("count", 5));

        (await Stored()).ShouldEqual("5:G:1");
    }

    [Theory]
    [InlineData(Summer, "Europe/Oslo", false)]
    [InlineData(Winter, "Europe/Oslo", false)]
    [InlineData(Summer, "Etc/UTC", false)]
    [InlineData(Summer, "Europe/Oslo", true)]
    [InlineData(Summer, "Etc/UTC", true)]
    public async Task should_change_the_row_when_removing_a_child(string instant, string zone, bool legacyTable)
    {
        await ArrangeTable(zone, legacyTable);
        await Apply(At(instant), 1, Set("joinId", "G"), AddChild("c1"));

        await Apply(At(instant), 2, RemoveChild("c1"));

        (await Stored()).ShouldEqual("0:G:0");
    }

    [Theory]
    [InlineData(Summer, "holding")]
    [InlineData(Summer, "by-child")]
    [InlineData(Summer, "in-root")]
    [InlineData(Winter, "holding")]
    [InlineData(Winter, "by-child")]
    [InlineData(Winter, "in-root")]
    public async Task should_give_the_parent_key_that_was_written(string instant, string lookup)
    {
        await Arrange("Europe/Oslo");
        await Apply(At(instant), 1, AddChild("c1"));

        var key = lookup switch
        {
            "holding" => (await _sink.FindKeysHoldingChild(RemoveChild("c1"))).Single(),
            "by-child" => (await _sink.TryFindRootKeyByChildValue(_childId, "c1")).Match(_ => _, _ => Key.Undefined),
            _ => (await _sink.TryFindRootKeyByChildValueInRoot(_childId, "c1", KeyFor(At(instant)))).Match(_ => _, _ => Key.Undefined)
        };

        key.Value.ShouldEqual(At(instant));
    }

    [Fact]
    public async Task should_delete_every_row_when_preparing_the_initial_run()
    {
        await Arrange("Europe/Oslo");
        await ArrangeTwoRowsWithTheLastInTheRepeatedHour();

        await _sink.PrepareInitialRun();

        (await Stored()).ShouldEqual(string.Empty);
    }

    async Task ArrangeTable(string zone, bool legacyTable)
    {
        await Arrange(zone);
        if (legacyTable)
        {
            await CreateLegacyTable();
        }
    }
}
