// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_another_handle_keeps_the_client_alive : mongodb_storage_connections
{
    readonly BsonDocument _document = new("_id", 1);
    IMongoCollection<BsonDocument> _releasedCollection;
    IMongoCollection<BsonDocument> _liveCollection;
    IMongoCollection<BsonDocument> _releasedDriverCollection;
    IMongoCollection<BsonDocument> _liveDriverCollection;
    Exception _error;

    void Establish()
    {
        var first = Open("acme", out _releasedDriverCollection);
        var second = Open("other", out _liveDriverCollection);
        _releasedCollection = first.GetCollection<BsonDocument>("events");
        _liveCollection = second.GetCollection<BsonDocument>("events");
        _connections.Release(first);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _releasedCollection.InsertOneAsync(_document));
        await _liveCollection.InsertOneAsync(_document);
    }

    [Fact] void should_refuse_the_write_on_the_released_handle() => _error.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] async Task should_not_reach_the_driver_for_the_released_handle() => await _releasedDriverCollection.DidNotReceive().InsertOneAsync(_document);
    [Fact] async Task should_still_write_through_the_live_handle() => await _liveDriverCollection.Received(1).InsertOneAsync(_document);
    [Fact] void should_keep_the_shared_client() => _client.DidNotReceive().Dispose();

    IMongoDatabase Open(string @namespace, out IMongoCollection<BsonDocument> collection)
    {
        var name = $"orders+es+{@namespace}";
        var database = Substitute.For<IMongoDatabase>();
        collection = Substitute.For<IMongoCollection<BsonDocument>>();
        database.GetCollection<BsonDocument>("events").Returns(collection);
        _client.GetDatabase(name, Arg.Any<MongoDatabaseSettings>()).Returns(database);
        return _connections.GetDatabase(StorageConnectionKind.Namespace, name, "orders", @namespace);
    }
}
