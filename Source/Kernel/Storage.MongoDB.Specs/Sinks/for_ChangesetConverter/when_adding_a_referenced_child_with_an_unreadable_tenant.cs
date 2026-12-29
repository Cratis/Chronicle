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

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChangesetConverter;

public class when_adding_a_referenced_child_with_an_unreadable_tenant : Specification
{
    const string Tenant = "not-a-guid";
    BsonDocument _update;

    async Task Because()
    {
        var schema = await JsonSchema.FromJsonAsync("""
            {
              "type": "object",
              "properties": { "children": { "$ref": "#/definitions/Children" } },
              "definitions": {
                "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } },
                "Child": { "type": "object", "properties": { "key": { "type": "object", "properties": {
                  "id": { "type": "string" }, "tenant": { "type": "string", "format": "guid" }
                } } } }
              }
            }
            """);
        var model = new ReadModelDefinition(
            "parents",
            "parents",
            "Parents",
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
        var expando = new ExpandoObjectConverter(formats);
        var mongo = new MongoDBConverter(expando, formats, model, NullLogger<MongoDBConverter>.Instance);
        var converter = new ChangesetConverter(model, mongo, Substitute.For<ISinkCollections>(), expando);
        var identifier = new ExpandoObject();
        var parts = (IDictionary<string, object?>)identifier;
        parts["id"] = "z";
        parts["tenant"] = Tenant;
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["key"] = identifier;
        var indexers = new ArrayIndexers([new ArrayIndexer("[children]", "key", identifier)]);
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Changes.Returns([new ChildAdded(child, "[children]", "key", identifier, indexers)]);

        var result = await converter.ToUpdateDefinition(new Key("root", indexers), changeset, 1);
        _update = result.UpdateDefinition!.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).AsBsonDocument;
    }

    [Fact] void should_write_the_tenant_as_supplied() => _update["$push"]["children"]["key"]["tenant"].AsString.ShouldEqual(Tenant);
}
