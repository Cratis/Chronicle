// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_it_is_removed_twice_concurrently : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    Task _first;
    Task _second;

    void Establish() => _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");

    async Task Because()
    {
        var write = _database.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        _first = _connections.Remove(_database);
        _second = _connections.Remove(_database);
        _write.SetResult();
        await write;
        await Task.WhenAll(_first, _second);
    }

    [Fact] void should_drop_the_database_once() => DropCalls.ShouldEqual(1);
}
