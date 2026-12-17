// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

[Collection(MongoDBCollection.Name)]
public class and_the_identifier_is_a_composite_id_of_a_replaced_list(MongoDBFixture fixture) : a_referenced_collection_with_composite_ids
{
    const string Parent = "legacy";
    const string Target = "target";
    const string Updated = "updated";

    readonly BsonDocument _sibling = Child("43", "sibling");
    readonly Key _root = new(Parent, ArrayIndexers.NoIndexers);
    MongoSinkHarness _harness;
    Sink _sink;
    IMongoCollection<BsonDocument> _parents;
    BsonArray _afterUpdate;
    BsonArray _afterRemoval;

    async Task Establish()
    {
        _harness = new MongoSinkHarness { Fixture = fixture };
        _sink = (Sink)_harness.CreateSink(_definition);
        _parents = _harness.Database.GetCollection<BsonDocument>("parents");
        await _parents.InsertOneAsync(new BsonDocument
        {
            ["_id"] = Parent,
            ["items"] = new BsonArray { Child("42", Target), _sibling }
        });
    }

    async Task Because()
    {
        var id = new ExpandoObject();
        var parts = (IDictionary<string, object?>)id;
        parts["number"] = "42";
        parts["scope"] = "a";
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, id)]);
        var key = new Key(Parent, indexers);

        await Apply(key, new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[items].name", Target, Updated, indexers)]), 1);
        _afterUpdate = await ReadItems();
        await Apply(key, new ChildRemoved(new ExpandoObject(), Items, Identifier, id), 2);
        _afterRemoval = await ReadItems();
    }

    [Fact] void should_update_only_the_matching_child() => _afterUpdate.ShouldEqual(new BsonArray { Child("42", Updated), _sibling });
    [Fact] void should_remove_only_the_matching_child() => _afterRemoval.ShouldEqual(new BsonArray { _sibling });

    void Destroy()
    {
        _sink?.Dispose();
        _harness?.Dispose();
    }

    static BsonDocument Child(string number, string name) => new()
    {
        ["id"] = new BsonDocument { ["scope"] = "a", ["number"] = number },
        ["name"] = name
    };

    async Task Apply(Key key, Change change, ulong sequenceNumber)
    {
        var state = (await _sink.FindOrDefault(_root))!;
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([change]);
        await _sink.ApplyChanges(key, changeset, sequenceNumber);
    }

    async Task<BsonArray> ReadItems() => (await _parents.Find(new BsonDocument("_id", Parent)).SingleAsync())["items"].AsBsonArray;
}
