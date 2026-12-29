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
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes;

[Collection(MongoDBCollection.Name)]
public class and_a_date_is_replaced_with_unreadable_text(MongoDBFixture fixture) : Specification
{
    [Theory]
    [InlineData(null)]
    [InlineData("not-a-date")]
    async Task should_clear_the_previously_stored_date(string? value)
    {
        using var harness = new MongoSinkHarness { Fixture = fixture };
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{"id":{"type":"string"},"day":{"type":"string","format":"date"}}}
            """);
        var model = new ReadModelDefinition(
            "dates",
            "dates",
            "Dates",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration,
            JsonSchema> { [ReadModelGeneration.First] 
= schema },
            []);
        var sink = harness.CreateSink(model);
        var collection = new SinkCollections(model, harness.Database).GetCollection();
        var key = new Key("root", ArrayIndexers.NoIndexers);
        var day = new DateOnly(2026, 12, 29);
        (await sink.ApplyChanges(key, Changes(new ExpandoObject(), new("day", null, day)), 1UL)).ShouldBeEmpty();
        var first = await collection.Find(Builders<BsonDocument>.Filter.Eq("_id", "root")).SingleAsync();
        DateOnly.FromDateTime(first["day"].AsBsonDateTime.ToUniversalTime()).ShouldEqual(day);

        var previous = (await sink.FindOrDefault(key))!;
        (await sink.ApplyChanges(key, Changes(previous, new("day", day, value)), 2UL)).ShouldBeEmpty();
        var updated = await collection.Find(Builders<BsonDocument>.Filter.Eq("_id", "root")).SingleAsync();

        updated["day"].ShouldEqual(BsonNull.Value);
    }

    static IChangeset<AppendedEvent, ExpandoObject> Changes(ExpandoObject state, PropertyDifference difference)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(state, [difference])]);
        return changeset;
    }
}
