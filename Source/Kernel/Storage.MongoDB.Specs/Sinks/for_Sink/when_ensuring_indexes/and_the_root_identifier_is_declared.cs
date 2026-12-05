// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_the_root_identifier_is_declared(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    IReadOnlyList<string> _indexes;

    async Task Establish()
    {
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("id", 1), new CreateIndexOptions { Name = "chronicle_idx_id" }));
        _sink = CreateSink(new IndexDefinition("id"));
    }

    async Task Because()
    {
        await _sink.EnsureIndexes();
        _indexes = await IndexNamesFor(CollectionName);
    }

    [Fact] void should_keep_the_builtin_identifier_index() => _indexes.ShouldContain("_id_");
    [Fact] void should_not_create_another_identifier_index() => _indexes.ShouldNotContain("chronicle_idx__id");
    [Fact] void should_drop_the_legacy_index() => _indexes.ShouldNotContain("chronicle_idx_id");
}
