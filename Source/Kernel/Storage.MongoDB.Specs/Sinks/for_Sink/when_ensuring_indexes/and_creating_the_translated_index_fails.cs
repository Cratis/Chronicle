// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

public class and_creating_the_translated_index_fails : given.a_sink_with_indexes
{
    readonly MongoException _failure = new("Index creation failed");
    Exception _error;

    public and_creating_the_translated_index_fails() => _indexedProperty = "items.id";

    void Establish()
    {
        _indexCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        _indexCursor.Current.Returns([new BsonDocument { ["name"] = "chronicle_idx_items_id", ["key"] = new BsonDocument("items.id", 1) }]);
        _indexManager.CreateOneAsync(
            Arg.Is<CreateIndexModel<BsonDocument>>(model => model.Options.Name == ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition("items.id")))),
            Arg.Any<CreateOneIndexOptions>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromException<string>(_failure));
    }

    async Task Because() => _error = await Catch.Exception(_sink.EnsureIndexes);

    [Fact]
    async Task should_not_drop_the_legacy_index()
    {
        _error.ShouldBeSame(_failure);
        await _indexManager.DidNotReceive().DropOneAsync("chronicle_idx_items_id", Arg.Any<CancellationToken>());
    }
}
