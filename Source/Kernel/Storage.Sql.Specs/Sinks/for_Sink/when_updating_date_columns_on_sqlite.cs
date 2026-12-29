// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public class when_updating_date_columns_on_sqlite : Specification
{
    static readonly DateOnly _day = new(2026, 12, 29);
    readonly Key _key = new("root", ArrayIndexers.NoIndexers);
    SqlSinkHarness _harness;
    ISink _sink;

    void Establish()
    {
        _harness = new();
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"id":{"type":"string"},"day":{"type":"string","format":"date"},"timestamp":{"type":"string","format":"date-time"},"birthday":{"type":"string","format":"date","compliance":[{"metadataType":"PII","details":""}]}}}
            """);
        _sink = _harness.CreateSink(new ReadModelDefinition(
            "dates",
            "projection_dates",
            "Dates",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []));
    }

    void Destroy() => _harness.Dispose();

    [Fact]
    async Task should_store_a_date_as_midnight_of_the_same_day()
    {
        await Write(1UL, new PropertyDifference("timestamp", null, _day));

        var row = (IDictionary<string, object?>)(await _sink.FindOrDefault(_key))!;
        row["timestamp"].ShouldEqual(_day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("")]
    async Task should_clear_a_date_when_the_new_value_cannot_be_used(string value)
    {
        await Write(1UL, new PropertyDifference("day", null, _day));
        var row = (IDictionary<string, object?>)(await _sink.FindOrDefault(_key))!;
        row["day"].ShouldEqual(_day);

        await Write(2UL, new PropertyDifference("day", _day, value));

        (await ReadStored("day")).ShouldEqual(DBNull.Value);
    }

    [Fact]
    async Task should_not_clear_a_protected_date_when_the_new_value_is_encrypted()
    {
        await Write(1UL, new PropertyDifference("birthday", null, _day));

        await Catch.Exception(() => Write(2UL, new PropertyDifference("birthday", _day, "bm90LWEtZGF0ZQ==")));

        (await ReadStored("birthday")).ShouldNotEqual(DBNull.Value);
    }

    async Task<object> ReadStored(string column)
    {
        await using var connection = new SqliteConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT day, birthday FROM projection_dates WHERE id = 'root'";
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).ShouldBeTrue();
        return reader[column];
    }

    async Task Write(EventSequenceNumber sequence, params PropertyDifference[] differences)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(new ExpandoObject(), differences)]);
        (await _sink.ApplyChanges(_key, changeset, sequence)).ShouldBeEmpty();
    }
}
