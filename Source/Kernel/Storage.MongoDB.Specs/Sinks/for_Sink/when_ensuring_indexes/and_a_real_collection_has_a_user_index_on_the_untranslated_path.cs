// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_a_real_collection_has_a_user_index_on_the_untranslated_path(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    IReadOnlyList<string> _indexes;

    async Task Establish()
    {
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument(ChildPath, 1), new CreateIndexOptions { Name = "items.id_1" }));
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("items.name", 1), new CreateIndexOptions { Name = "chronicle_idx_items_id" }));
        _sink = CreateSink(new IndexDefinition(ChildPath));
    }

    async Task Because()
    {
        await _sink.EnsureIndexes();
        _indexes = await IndexNamesFor(CollectionName);
    }

    [Fact] void should_create_the_translated_index() => _indexes.ShouldContain(ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition(ChildPath))));
    [Fact] void should_preserve_the_index_that_only_matches_the_legacy_key() => _indexes.ShouldContain("items.id_1");
    [Fact] void should_preserve_the_index_that_only_matches_the_legacy_name() => _indexes.ShouldContain("chronicle_idx_items_id");
}
