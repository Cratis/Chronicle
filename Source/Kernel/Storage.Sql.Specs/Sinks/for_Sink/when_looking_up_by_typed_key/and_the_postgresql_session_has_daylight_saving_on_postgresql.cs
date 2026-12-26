// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_postgresql_session_has_daylight_saving_on_postgresql(PostgreSqlFixture fixture) : a_sink_with_a_typed_key<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness() => new() { Fixture = fixture };

    [Theory]
    [InlineData("2024-07-01T12:00:00Z", SinkWriteMode.Always)]
    [InlineData("2024-07-01T12:00:00Z", SinkWriteMode.GuardedUpsert)]
    [InlineData("2024-07-01T12:00:00Z", SinkWriteMode.ExactlyOnce)]
    [InlineData("2024-01-15T12:00:00Z", SinkWriteMode.Always)]
    [InlineData("2024-01-15T12:00:00Z", SinkWriteMode.GuardedUpsert)]
    [InlineData("2024-10-26T23:30:00Z", SinkWriteMode.Always)]
    [InlineData("2024-10-27T02:30:00Z", SinkWriteMode.Always)]
    public async Task should_keep_one_row_for_an_ordinary_hour(string instant, SinkWriteMode mode)
    {
        var key = At(instant);
        await ArrangeSessionIn("Europe/Oslo");

        await Write(key, 1, 1, mode);
        (await Count(key)).ShouldEqual(1);
        await Write(key, 2, 2, mode);

        (await Count(key)).ShouldEqual(2);
        (await Rows()).ShouldEqual(1);
        await Remove(key, 3, mode);
        (await Rows()).ShouldEqual(0);
    }

    [Theory]
    [InlineData("2024-10-27T00:30:00Z")]
    [InlineData("2024-10-27T01:30:00Z")]
    public async Task should_refuse_every_keyed_use_of_the_repeated_hour(string instant)
    {
        var key = At(instant);
        await ArrangeSessionIn("Europe/Oslo");
        await InsertRowAtTheRepeatedHour();

        foreach (var mode in new[] { SinkWriteMode.Always, SinkWriteMode.GuardedUpsert, SinkWriteMode.ExactlyOnce })
        {
            (await Catch.Exception(() => Write(key, 1, 3, mode))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
            (await Catch.Exception(() => Remove(key, 4, mode))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        }

        (await Catch.Exception(() => Count(key))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Catch.Exception(() => PrimaryCount(key))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Catch.Exception(() => _sink.GetLastHandledPosition(KeyFor(key)))).ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Rows()).ShouldEqual(1);
    }

    [Fact]
    public async Task should_keep_listing_rows_of_the_repeated_hour()
    {
        await ArrangeSessionIn("Europe/Oslo");
        await InsertRowAtTheRepeatedHour();

        var result = await _sink.GetInstances();

        result.Instances.Count().ShouldEqual(1);
    }

    [Fact]
    public async Task should_not_refuse_under_utc()
    {
        await ArrangeSessionIn("UTC");

        await Write(At("2024-10-27T00:30:00Z"), 1);
        await Write(At("2024-10-27T01:30:00Z"), 2);

        (await Rows()).ShouldEqual(2);
    }

    static DateTime At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture).UtcDateTime;

    async Task InsertRowAtTheRepeatedHour()
    {
        await Write(At("2024-07-01T12:00:00Z"), 1);
        await using var context = OpenInspectionContext();
        await context.Database.ExecuteSqlRawAsync("UPDATE typed_keys SET id = '2024-10-27 02:30:00'");
    }

    async Task ArrangeSessionIn(string zone)
    {
        Arrange(TypedKeys.For("date-time-utc").Schema);
        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The zone and database name come from the specification.
        command.CommandText = $"ALTER DATABASE \"{connection.Database}\" SET timezone = '{zone}'";
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();
        command.CommandText = """
            CREATE TABLE typed_keys (
                id timestamp without time zone PRIMARY KEY,
                count integer,
                "__lastHandledEventSequenceNumber" bigint,
                __initialized boolean NOT NULL DEFAULT TRUE
            )
            """;
        await command.ExecuteNonQueryAsync();
        NpgsqlConnection.ClearPool(connection);
    }
}
