// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_one_call_reaches_the_repeated_hour_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    public static TheoryData<string> Changes => ["join", "child-removal", "cycle"];

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task should_write_nothing_when_the_last_row_is_refused(string shape)
    {
        await Arrange("Europe/Oslo");
        await ArrangeTwoRowsWithTheLastInTheRepeatedHour();
        var before = await Stored();
        Change[] changes = shape switch
        {
            "join" => [Join("count", 5)],
            "child-removal" => [RemoveChild("c1")],
            _ => [Set("count", 7), Join("count", 5)]
        };

        foreach (var attempt in new[] { 1, 2 })
        {
            (await Catch.Exception(() => Apply(At(Winter), 3, changes))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
            (await Stored()).ShouldEqual(before);
        }
    }

    [Theory]
    [InlineData(SinkWriteMode.Always)]
    [InlineData(SinkWriteMode.GuardedUpsert)]
    public async Task should_write_nothing_when_the_key_of_a_cycle_is_refused(SinkWriteMode mode)
    {
        await Arrange("Europe/Oslo");
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("joinId", "G"));

        var error = await Catch.Exception(() => Apply(At(Repeated), 2, mode, Set("count", 7), Join("count", 5)));

        error.ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Stored()).ShouldEqual("0:G:0");
    }

    [Fact]
    public async Task should_refuse_an_isolated_replace_and_a_lookup_within_a_root()
    {
        await Arrange("Europe/Oslo");
        await ArrangeTwoRowsWithTheLastInTheRepeatedHour();
        var before = await Stored();
        PropertyPath childId = "children.id";

        var replace = await Catch.Exception(() => _sink.ReplaceIsolated(KeyFor(At(Repeated)), null, 9));
        var lookup = await Catch.Exception(() => _sink.TryFindRootKeyByChildValueInRoot(childId, "c1", KeyFor(At(Repeated))));

        replace.ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        lookup.ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Stored()).ShouldEqual(before);
    }
}
