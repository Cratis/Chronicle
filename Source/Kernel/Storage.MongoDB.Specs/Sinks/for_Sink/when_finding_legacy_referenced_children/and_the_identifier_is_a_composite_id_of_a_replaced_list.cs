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

    readonly BsonDocument _sibling = Child("sibling").Add("_id", new BsonDocument { ["_id"] = "other", ["tenant"] = "t" });
    readonly Key _root = new(Parent, ArrayIndexers.NoIndexers);
    MongoSinkHarness _harness;
    Sink _sink;
    IMongoCollection<BsonDocument> _parents;
    BsonArray _afterUpdate;
    BsonArray _afterRemoval;
    object? _foundRoot;
    object? _foundScopedRoot;
    bool _foundAfterRemoval;

    async Task Establish()
    {
        _harness = new MongoSinkHarness { Fixture = fixture };
        _sink = (Sink)_harness.CreateSink(_definition);
        _parents = _harness.Database.GetCollection<BsonDocument>("parents");
        await _parents.InsertOneAsync(new BsonDocument
        {
            ["_id"] = Parent,
            ["items"] = new BsonArray { Child(Target), _sibling }
        });
    }

    async Task Because()
    {
        var id = new ExpandoObject();
        var parts = (IDictionary<string, object?>)id;
        parts["tenant"] = "t";
        parts["id"] = "a";
        var path = new PropertyPath("[items].id");
        var found = await _sink.TryFindRootKeyByChildValue(path, id);
        _foundRoot = found.TryGetValue(out var foundKey) ? foundKey.Value : null;
        var scoped = await _sink.TryFindRootKeyByChildValueInRoot(path, id, _root);
        _foundScopedRoot = scoped.TryGetValue(out var scopedKey) ? scopedKey.Value : null;
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, id)]);
        var key = new Key(Parent, indexers);

        await Apply(key, new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[items].name", Target, Updated, indexers)]), 1);
        _afterUpdate = await ReadItems();
        await Apply(key, new ChildRemoved(new ExpandoObject(), Items, Identifier, id), 2);
        _afterRemoval = await ReadItems();
        _foundAfterRemoval = (await _sink.TryFindRootKeyByChildValue(path, id)).TryGetValue(out _);
    }

    [Fact] void should_find_the_root_by_the_legacy_child() => _foundRoot.ShouldEqual(Parent);
    [Fact] void should_find_the_legacy_child_when_scoped_to_its_root() => _foundScopedRoot.ShouldEqual(Parent);
    [Fact] void should_update_only_the_matching_child() => _afterUpdate.ShouldEqual(new BsonArray { Child(Updated), _sibling });
    [Fact] void should_remove_only_the_matching_child() => _afterRemoval.ShouldEqual(new BsonArray { _sibling });
    [Fact] void should_not_find_the_root_by_the_siblings_raw_alias() => _foundAfterRemoval.ShouldBeFalse();

    void Destroy()
    {
        _sink?.Dispose();
        _harness?.Dispose();
    }

    static BsonDocument Child(string name) => new()
    {
        ["id"] = new BsonDocument { ["id"] = "a", ["tenant"] = "t" },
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
