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

public class and_an_array_is_named_like_a_generated_identifier : Specification
{
    ChangesetConverter _converter;
    UpdateDefinitionAndArrayFilters _result;
    BsonDocument _update;
    BsonDocument[] _filters;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"employees":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"address":{"type":"object","properties":{"companyName":{"type":"string"}}}}}},"employeesMatch1":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"address":{"type":"object","properties":{"companyName":{"type":"string"}}}}}}}}
            """);
        var readModel = new ReadModelDefinition("generated-identifier", "GeneratedIdentifier", "GeneratedIdentifier", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, ReadModelObserverIdentifier.Unspecified, SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []);
        var formats = new TypeFormats();
        var expando = new ExpandoObjectConverter(formats);
        _converter = new ChangesetConverter(readModel, new MongoDBConverter(expando, formats, readModel, NullLogger<MongoDBConverter>.Instance), Substitute.For<ISinkCollections>(), expando);
    }

    async Task Because()
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns(
        [
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [Difference("first")]),
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [Difference("second")]),
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [Difference("third", "employeesMatch1")])
        ]);
        _result = await _converter.ToUpdateDefinition(new Key("parent", ArrayIndexers.NoIndexers), changeset, EventSequenceNumber.Unavailable);
        _update = _result.UpdateDefinition.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).AsBsonDocument["$set"].AsBsonDocument;
        _filters = [.. _result.ArrayFilters.Select(_ => _.Document)];
    }

    [Fact] void should_filter_every_child_under_a_distinct_identifier() => _filters.Select(Identifier).Distinct().Count().ShouldEqual(3);
    [Fact] void should_keep_the_declared_identifier_for_the_first_child() => _update["employees.$[employees].address.companyName"].AsString.ShouldEqual("Cratis");

    [Fact]
    void should_write_each_child_of_each_array_through_the_identifier_filtering_it()
    {
        foreach (var filter in _filters)
        {
            var array = filter[0].AsString == "third" ? "employeesMatch1" : "employees";
            _update[$"{array}.$[{Identifier(filter)}].address.companyName"].AsString.ShouldEqual("Cratis");
        }
    }

    static string Identifier(BsonDocument filter) => filter.Names.Single()[..filter.Names.Single().IndexOf('.')];

    static PropertyDifference Difference(string employeeId, string array = "employees") =>
        new($"[{array}].address.companyName", null, "Cratis", new ArrayIndexers([new ArrayIndexer($"[{array}]", "id", employeeId)]));
}
