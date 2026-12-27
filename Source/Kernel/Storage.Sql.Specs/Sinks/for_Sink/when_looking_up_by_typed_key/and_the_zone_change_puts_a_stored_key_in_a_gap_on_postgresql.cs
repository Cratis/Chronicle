// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_zone_change_puts_a_stored_key_in_a_gap_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    Exception? _error;
    string _stored;

    async Task Establish()
    {
        await Arrange("UTC");
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("joinId", "G"));
        await Apply(At("2024-03-31T02:30:00Z"), 2, Set("joinId", "G"));
        await SetDatabaseTimeZone("Europe/Oslo");
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => Apply(At(Winter), 3, Join("count", 5)));
        _stored = await Stored();
    }

    [Fact] public void should_refuse_the_key() => _error.ShouldBeOfExactType<DateTimeKeyNotInTimeZone>();
    [Fact] public void should_name_the_read_model() => _error!.Message.ShouldContain("time-keys");
    [Fact] public void should_name_the_time_zone() => _error!.Message.ShouldContain("Europe/Oslo");
    [Fact] public void should_leave_both_rows_unchanged() => _stored.ShouldEqual("0:G:0;0:G:0");
}
