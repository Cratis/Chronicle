// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

[Collection(MongoDBCollection.Name)]
public class and_the_identifier_path_is_dotted(MongoDBFixture fixture) : a_referenced_collection_with_composite_ids
{
    const string Parent = "legacy";

    MongoSinkHarness _harness;
    Sink _sink;
    object? _foundRoot;

    async Task Establish()
    {
        _harness = new MongoSinkHarness { Fixture = fixture };
        _sink = (Sink)_harness.CreateSink(_definition);
        await _harness.Database.GetCollection<BsonDocument>("parents").InsertOneAsync(new BsonDocument
        {
            ["_id"] = Parent,
            ["items"] = new BsonArray
            {
                new BsonDocument { ["id"] = new BsonDocument { ["id"] = "a", ["tenant"] = "t" }, ["name"] = "target" },
                new BsonDocument { ["_id"] = new BsonDocument { ["_id"] = "other", ["tenant"] = "t" }, ["name"] = "sibling" }
            }
        });
    }

    async Task Because()
    {
        var id = new ExpandoObject();
        var parts = (IDictionary<string, object?>)id;
        parts["id"] = "a";
        parts["tenant"] = "t";
        var found = await _sink.TryFindRootKeyByChildValue(new PropertyPath("items.id"), id);
        _foundRoot = found.TryGetValue(out var key) ? key.Value : null;
    }

    [Fact] void should_find_the_root_of_the_legacy_child_beside_a_sibling_with_a_stored_identifier() => _foundRoot.ShouldEqual(Parent);

    void Destroy()
    {
        _sink?.Dispose();
        _harness?.Dispose();
    }
}
