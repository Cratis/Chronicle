// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_two_sinks_ensure_a_translated_index_concurrently(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    Sink _otherSink;
    IReadOnlyList<string> _indexes;

    async Task Establish()
    {
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument(ChildPath, 1), new CreateIndexOptions { Name = "chronicle_idx_items_id" }));
        var declared = new IndexDefinition(ChildPath);
        _sink = CreateSink(declared);
        _otherSink = CreateSink(declared);
    }

    async Task Because()
    {
        await Task.WhenAll(_sink.EnsureIndexes(), _otherSink.EnsureIndexes());
        _indexes = await IndexNamesFor(CollectionName);
    }

    [Fact] void should_leave_exactly_one_translated_index() => _indexes.Count(name => name == ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition(ChildPath)))).ShouldEqual(1);
    [Fact] void should_drop_the_legacy_index() => _indexes.ShouldNotContain("chronicle_idx_items_id");
}
