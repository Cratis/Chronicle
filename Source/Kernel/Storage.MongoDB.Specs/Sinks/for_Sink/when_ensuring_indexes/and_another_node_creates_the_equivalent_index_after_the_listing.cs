// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

[Collection(MongoDBCollection.Name)]
public class and_another_node_creates_the_equivalent_index_after_the_listing(MongoDBFixture fixture) : a_real_collection_of_roots_with_children(fixture)
{
    Exception _error;
    List<BsonDocument> _indexes;

    async Task Establish()
    {
        var real = _collection;
        var emptyListing = Substitute.For<IAsyncCursor<BsonDocument>>();
        emptyListing.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);

        // The first listing is stale: an older node creates its index under its own name after it was taken.
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(emptyListing), _ => real.Indexes.ListAsync());
        indexes.CreateOneAsync(Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(call => real.Indexes.CreateOneAsync(call.Arg<CreateIndexModel<BsonDocument>>(), call.Arg<CreateOneIndexOptions>(), call.Arg<CancellationToken>()));
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.Indexes.Returns(indexes);
        collection.CollectionNamespace.Returns(real.CollectionNamespace);
        collection.Database.Returns(real.Database);

        await real.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("name", 1), new CreateIndexOptions { Name = "chronicle_idx_name" }));
        _collection = collection;
        _sink = CreateSink(new IndexDefinition("name"));
    }

    async Task Because()
    {
        _error = await Catch.Exception(_sink.EnsureIndexes);
        _indexes = await (await _rawDatabase.GetCollection<BsonDocument>(CollectionName).Indexes.ListAsync()).ToListAsync();
    }

    [Fact] void should_not_throw() => _error.ShouldBeNull();
    [Fact] void should_leave_exactly_one_index_on_the_key() => _indexes.Count(index => index["key"].AsBsonDocument == new BsonDocument("name", 1)).ShouldEqual(1);
}
