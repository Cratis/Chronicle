// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_a_real_collection_has_an_untranslated_child_identifier_index(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    IReadOnlyList<string> _indexes;
    IReadOnlyList<string> _indexesAfterRetry;

    async Task Establish()
    {
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument(ChildPath, 1), new CreateIndexOptions { Name = "chronicle_idx_items_id" }));
        _sink = CreateSink(new IndexDefinition(ChildPath));
    }

    async Task Because()
    {
        await _sink.EnsureIndexes();
        _indexes = await IndexNamesFor(CollectionName);
        await _sink.EnsureIndexes();
        _indexesAfterRetry = await IndexNamesFor(CollectionName);
    }

    [Fact] void should_create_the_translated_index() => _indexes.ShouldContain(ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition(ChildPath))));
    [Fact] void should_drop_the_legacy_index() => _indexes.ShouldNotContain("chronicle_idx_items_id");
    [Fact] void should_leave_the_indexes_unchanged_on_the_second_call() => _indexesAfterRetry.ShouldEqual(_indexes);
}
