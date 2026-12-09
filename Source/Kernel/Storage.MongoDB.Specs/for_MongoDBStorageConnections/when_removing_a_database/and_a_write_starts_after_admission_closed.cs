// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_a_write_starts_after_admission_closed : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    Exception? _error;
    int _insertsReachingTheCollection;

    void Establish() => _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");

    async Task Because()
    {
        var collection = _database.GetCollection<BsonDocument>("events");
        var write = collection.InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_database);
        _error = await Catch.Exception(async () => await collection.InsertOneAsync(new BsonDocument()));
        _insertsReachingTheCollection = InsertCalls;
        _write.SetResult();
        await write;
        await removal;
    }

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_forward_the_write_to_the_collection() => _insertsReachingTheCollection.ShouldEqual(1);
}
