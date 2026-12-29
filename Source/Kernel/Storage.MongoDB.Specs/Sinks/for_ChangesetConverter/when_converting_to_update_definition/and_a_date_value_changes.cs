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
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChangesetConverter.when_converting_to_update_definition;

public class and_a_date_value_changes : Specification
{
    static readonly DateOnly _day = new(2026, 12, 29);
    ChangesetConverter _converter;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"id":{"type":"string"},"day":{"type":"string","format":"date"},"timestamp":{"type":"string","format":"date-time"}}}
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
        var formats = new TypeFormats();
        var expandoConverter = new ExpandoObjectConverter(formats);
        var mongoConverter = new MongoDBConverter(expandoConverter, formats, model, NullLogger<MongoDBConverter>.Instance);
        _converter = new(model, mongoConverter, Substitute.For<ISinkCollections>(), expandoConverter);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-date")]
    async Task should_overwrite_the_existing_date_with_null(string value)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["day"] = _day;
        var set = await RenderSet(state, new PropertyDifference("day", _day, value));

        set["day"].ShouldEqual(BsonNull.Value);
    }

    [Fact]
    async Task should_write_a_date_as_utc_midnight_of_the_same_day()
    {
        var set = await RenderSet(new ExpandoObject(), new PropertyDifference("timestamp", null, _day));

        set["timestamp"].AsBsonDateTime.ToUniversalTime().ShouldEqual(_day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
    }

    async Task<BsonDocument> RenderSet(ExpandoObject state, PropertyDifference difference)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(state, [difference])]);
        var result = await _converter.ToUpdateDefinition(new Key("root", ArrayIndexers.NoIndexers), changeset, 42UL);
        var update = result.UpdateDefinition.Render(new RenderArgs<BsonDocument>(BsonSerializer.LookupSerializer<BsonDocument>(), BsonSerializer.SerializerRegistry));
        return update.AsBsonDocument["$set"].AsBsonDocument;
    }
}
