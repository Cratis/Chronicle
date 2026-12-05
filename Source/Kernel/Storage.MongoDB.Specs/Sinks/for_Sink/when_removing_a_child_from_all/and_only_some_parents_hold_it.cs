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
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_removing_a_child_from_all;

[Collection(MongoDBCollection.Name)]
public class and_only_some_parents_hold_it(MongoDBFixture fixture) : Specification
{
    const string Container = "parents";
    const string Schema = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "items": { "type": "array", "items": { "type": "object", "properties": { "id": { "type": "string" } } } }
          }
        }
        """;

    readonly MongoSinkHarness _harness = new() { Fixture = fixture };
    ISink _sink = default!;
    IMongoCollection<BsonDocument> _parents = default!;
    Dictionary<string, BsonArray> _itemsByParent = default!;
    long _matchedParents;

    async Task Establish()
    {
        _sink = _harness.CreateSink(new ReadModelDefinition(
            Container,
            Container,
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(Schema) },
            []));
        _parents = _harness.Database.GetCollection<BsonDocument>(Container);
        await _parents.InsertManyAsync([Parent("first", "c1"), Parent("second", "c1"), Parent("unrelated", "c2")]);
        await _harness.Database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2));
    }

    async Task Because()
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([new ChildRemovedFromAll("[items]", "id", "c1", ArrayIndexers.NoIndexers)]);
        await _sink.ApplyChanges(new Key("c1", ArrayIndexers.NoIndexers), changeset, EventSequenceNumber.First);

        var profile = await _harness.Database.GetCollection<BsonDocument>("system.profile").Find(new BsonDocument
        {
            { "ns", _parents.CollectionNamespace.FullName },
            { "op", "update" }
        }).FirstAsync();
        _matchedParents = profile["nMatched"].ToInt64();
        var parents = await _parents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
        _itemsByParent = parents.ToDictionary(parent => parent["_id"].AsString, parent => parent["items"].AsBsonArray);
    }

    void Destroy() => _harness.Dispose();

    static BsonDocument Parent(string id, string childId) => new()
    {
        { "_id", id },
        { "items", new BsonArray { new BsonDocument("_id", childId) } }
    };

    [Fact]
    void should_remove_the_child_from_both_holders()
    {
        _itemsByParent["first"].ShouldBeEmpty();
        _itemsByParent["second"].ShouldBeEmpty();
    }

    [Fact] void should_keep_the_unrelated_child() => _itemsByParent["unrelated"].Single().AsBsonDocument["_id"].AsString.ShouldEqual("c2");
    [Fact] void should_match_only_the_parents_holding_the_child() => _matchedParents.ShouldEqual(2L);
}
