// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_a_legacy_named_index_has_a_different_collation(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    List<BsonDocument> _indexes;

    async Task Establish()
    {
        var english = new Collation("en");
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("name", 1), new CreateIndexOptions { Name = "chronicle_idx_name", Collation = english }));
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument(ChildPath, 1), new CreateIndexOptions { Name = "chronicle_idx_items_id", Collation = english }));
        _sink = CreateSink(new IndexDefinition("name"), new IndexDefinition(ChildPath));
    }

    async Task Because()
    {
        await _sink.EnsureIndexes();
        _indexes = await (await _collection.Indexes.ListAsync()).ToListAsync();
    }

    [Fact] void should_not_reuse_the_index_as_satisfying_the_declaration() => _indexes.Count(index => index["key"].AsBsonDocument == new BsonDocument("name", 1) && !index.Contains("collation")).ShouldEqual(1);
    [Fact] void should_not_drop_the_legacy_index() => _indexes.Exists(index => index["name"] == "chronicle_idx_items_id").ShouldBeTrue();
    [Fact] void should_create_the_translated_index() => _indexes.Exists(index => index["key"].AsBsonDocument == new BsonDocument(QueriedPath, 1)).ShouldBeTrue();
}
