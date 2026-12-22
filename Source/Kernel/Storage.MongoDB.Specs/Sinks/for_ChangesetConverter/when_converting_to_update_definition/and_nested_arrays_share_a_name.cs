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
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChangesetConverter.when_converting_to_update_definition;

public class and_nested_arrays_share_a_name : Specification
{
    ChangesetConverter _converter;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"items":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"address":{"type":"object","properties":{"items":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"name":{"type":"string"}}}}}}}}}}}
            """);
        var readModel = new ReadModelDefinition("same-named-arrays", "SameNamedArrays", "SameNamedArrays", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, ReadModelObserverIdentifier.Unspecified, SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []);
        var formats = new TypeFormats();
        var expando = new ExpandoObjectConverter(formats);
        _converter = new ChangesetConverter(readModel, new MongoDBConverter(expando, formats, readModel, NullLogger<MongoDBConverter>.Instance), Substitute.For<ISinkCollections>(), expando);
    }

    [Theory]
    [InlineData("outer", "inner")]
    [InlineData("same", "same")]
    public async Task should_position_each_array_with_its_own_filter(string outer, string inner)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [Difference(outer, inner)])]);
        var result = await _converter.ToUpdateDefinition(new Key("parent", ArrayIndexers.NoIndexers), changeset, EventSequenceNumber.Unavailable);
        var update = result.UpdateDefinition.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).AsBsonDocument["$set"].AsBsonDocument;

        update["items.$[items].address.items.$[itemsNested1].name"].AsString.ShouldEqual("Cratis");
        result.ArrayFilters.Select(_ => _.Document.ToJson()).ShouldContainOnly(
            new BsonDocument("items._id", outer).ToJson(),
            new BsonDocument("itemsNested1._id", inner).ToJson());
    }

    static PropertyDifference Difference(string outer, string inner) =>
        new("[items].address.[items].name", null, "Cratis", new ArrayIndexers([new ArrayIndexer("[items]", "id", outer), new ArrayIndexer("[items].address.[items]", "id", inner)]));
}
