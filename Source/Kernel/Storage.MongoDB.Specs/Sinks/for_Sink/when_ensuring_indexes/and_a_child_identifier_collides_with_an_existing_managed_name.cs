// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_a_child_identifier_collides_with_an_existing_managed_name(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    Exception _error;
    List<BsonDocument> _indexes;

    async Task Establish()
    {
        // Created by an earlier version: the flattened top-level field took the name the child identifier also maps to.
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("items__id", 1), new CreateIndexOptions { Name = "chronicle_idx_items__id" }));
        _sink = CreateSink(new IndexDefinition(ChildPath), new IndexDefinition("items__id"));
    }

    async Task Because()
    {
        _error = await Catch.Exception(async () =>
        {
            await _sink.EnsureIndexes();
            await _sink.EnsureIndexes();
        });
        _indexes = await (await _collection.Indexes.ListAsync()).ToListAsync();
    }

    [Fact] void should_not_throw() => _error.ShouldBeNull();
    [Fact] void should_index_the_stored_child_identifier_once() => _indexes.Count(index => index["key"].AsBsonDocument == new BsonDocument(QueriedPath, 1)).ShouldEqual(1);
    [Fact] void should_keep_the_flattened_field_indexed_once() => _indexes.Count(index => index["key"].AsBsonDocument == new BsonDocument("items__id", 1)).ShouldEqual(1);
}
