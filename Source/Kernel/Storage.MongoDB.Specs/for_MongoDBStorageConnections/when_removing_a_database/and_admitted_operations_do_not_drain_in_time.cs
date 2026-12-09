// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReadModelChangeStreams.given;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_admitted_operations_do_not_drain_in_time : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    Task _pendingWrite;
    Task _secondWrite;
    Exception? _error;
    int _insertsAfterTimeout;
    IMongoDatabase? _acquiredAfterTimeout;

    void Establish()
    {
        _connections = new(
            Options.Create(new MongoDBOptions { Server = "mongodb://configured:27017", Database = "chronicle" }),
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, _resolutionOptions, _resolverFactory),
            _clientManager)
        {
            Time = new an_immediate_time_provider()
        };
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    async Task Because()
    {
        var collection = _database.GetCollection<BsonDocument>("events");
        _pendingWrite = collection.InsertOneAsync(new BsonDocument());
        _error = await Catch.Exception(() => _connections.Remove(_database));
        _secondWrite = collection.InsertOneAsync(new BsonDocument());
        _insertsAfterTimeout = InsertCalls;
        _acquiredAfterTimeout = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    [Fact] void should_fail_the_removal_as_timed_out() => _error.ShouldBeOfExactType<DatabaseRemovalTimedOut>();
    [Fact] void should_not_drop_the_database() => DropCalls.ShouldEqual(0);
    [Fact] void should_accept_operations_on_the_handle_again() => _insertsAfterTimeout.ShouldEqual(2);
    [Fact] void should_clear_the_tombstone() => _acquiredAfterTimeout.ShouldNotBeNull();

    async Task Destroy()
    {
        _write.SetResult();
        await _pendingWrite;
        await _secondWrite;
    }
}
