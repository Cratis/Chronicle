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

public class and_one_change_updates_several_children_of_the_same_array : Specification
{
    ChangesetConverter _converter;
    UpdateDefinitionAndArrayFilters _result;
    BsonDocument _update;
    BsonDocument[] _filters;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"employees":{"type":"array","items":{"type":"object","properties":{"id":{"type":"string"},"address":{"type":"object","properties":{"companyName":{"type":"string"}}}}}}}}
            """);
        var readModel = new ReadModelDefinition("several-children", "SeveralChildren", "SeveralChildren", ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, ReadModelObserverIdentifier.Unspecified, SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []);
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
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [Difference("second")])
        ]);
        _result = await _converter.ToUpdateDefinition(new Key("parent", ArrayIndexers.NoIndexers), changeset, EventSequenceNumber.Unavailable);
        _update = _result.UpdateDefinition.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)).AsBsonDocument["$set"].AsBsonDocument;
        _filters = [.. _result.ArrayFilters.Select(_ => _.Document)];
    }

    [Fact] void should_give_each_child_a_filter_of_its_own() => _filters.Length.ShouldEqual(2);
    [Fact] void should_filter_each_child_under_a_distinct_identifier() => _filters.Select(_ => _.Names.Single()).Distinct().Count().ShouldEqual(2);

    [Fact]
    void should_write_each_child_through_the_identifier_filtering_it()
    {
        foreach (var filter in _filters)
        {
            var identifierPath = filter.Names.Single();
            var identifier = identifierPath[..identifierPath.IndexOf('.')];
            _update[$"employees.$[{identifier}].address.companyName"].AsString.ShouldEqual("Cratis");
        }
    }

    [Fact] void should_keep_both_children_identified_by_their_ids() => _filters.Select(_ => _[0].AsString).ShouldContainOnly("first", "second");

    static PropertyDifference Difference(string employeeId) =>
        new("[employees].address.companyName", null, "Cratis", new ArrayIndexers([new ArrayIndexer("[employees]", "id", employeeId)]));
}
