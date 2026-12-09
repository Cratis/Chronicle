// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_an_admitted_write_is_pending : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    int _dropsWhilePending;

    void Establish() => _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");

    async Task Because()
    {
        var write = _database.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_database);
        _dropsWhilePending = DropCalls;
        _write.SetResult();
        await write;
        await removal;
    }

    [Fact] void should_not_drop_while_the_write_is_pending() => _dropsWhilePending.ShouldEqual(0);
    [Fact] void should_drop_once_after_the_write_completes() => DropCalls.ShouldEqual(1);
}
