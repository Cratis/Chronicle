// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceDatabase;

public class when_dropping_with_an_admitted_write : a_namespace_with_a_paused_write
{
    EventStoreNamespaceDatabase _database;
    int _dropsWhilePending;

    void Establish() =>
        _database = new(
            "orders",
            "acme",
            _clientManager,
            Options.Create(new MongoDBOptions { Server = "mongodb://configured:27017", Database = "chronicle" }),
            connections: _connections);

    async Task Because()
    {
        var write = _database.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var drop = _database.Drop();
        _dropsWhilePending = DropCalls;
        _write.SetResult();
        await write;
        await drop;
    }

    [Fact] void should_not_drop_the_database_while_the_write_is_pending() => _dropsWhilePending.ShouldEqual(0);
    [Fact] void should_drop_the_database_once_the_write_completed() => DropCalls.ShouldEqual(1);
}
