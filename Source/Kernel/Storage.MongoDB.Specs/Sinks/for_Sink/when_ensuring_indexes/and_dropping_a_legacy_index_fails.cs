// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

public class and_dropping_a_legacy_index_fails : given.a_sink_with_indexes
{
    public and_dropping_a_legacy_index_fails() => _indexedProperty = "items.id";

    void Establish()
    {
        _indexCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        _indexCursor.Current.Returns([new BsonDocument { ["name"] = "chronicle_idx_items_id", ["key"] = new BsonDocument("items.id", 1) }]);
        var failure = new MongoCommandException(
            new ConnectionId(new ServerId(new ClusterId(), new System.Net.DnsEndPoint("localhost", 27017))),
            "Index drop failed",
            new BsonDocument("dropIndexes", "EventTypeStatistics"),
            new BsonDocument { ["ok"] = 0, ["code"] = 13, ["codeName"] = "Unauthorized", ["errmsg"] = "Unauthorized" });
        _indexManager.DropOneAsync("chronicle_idx_items_id", Arg.Any<CancellationToken>()).Returns(Task.FromException(failure));
    }

    async Task Because() => await _sink.EnsureIndexes();

    [Fact]
    void should_create_the_translated_index() =>
        _indexManager.Received(1).CreateOneAsync(
            Arg.Is<CreateIndexModel<BsonDocument>>(model => model.Options.Name == ReadModelIndexKeys.Name(ReadModelIndexKeys.Stored(new IndexDefinition("items.id")))),
            Arg.Any<CreateOneIndexOptions>(),
            Arg.Any<CancellationToken>());

    [Fact]
    async Task should_attempt_to_drop_the_legacy_index() =>
        await _indexManager.Received(1).DropOneAsync("chronicle_idx_items_id", Arg.Any<CancellationToken>());
}
