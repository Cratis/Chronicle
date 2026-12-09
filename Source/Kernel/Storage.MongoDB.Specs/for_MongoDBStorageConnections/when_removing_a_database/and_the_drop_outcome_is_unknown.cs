// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using System.Net;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// The drop's reply is lost after the server may have applied it. The handles must stay closed, so a stale write cannot
/// recreate the database, and the retry drops again without reopening them.
/// </summary>
public class and_the_drop_outcome_is_unknown : mongodb_storage_connections
{
    const string DatabaseName = "orders+es+acme";

    IMongoDatabase _database;
    int _drops;
    Exception? _firstAttempt;
    Exception? _writeBeforeRetry;
    Exception? _openBeforeRetry;
    Exception? _writeDuringRetry;
    Exception? _retry;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
        _client.DropDatabaseAsync(DatabaseName, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (++_drops == 1)
            {
                return Task.FromException(new MongoConnectionException(new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("orders-db", 27017))), "The connection was lost after the drop was sent."));
            }

            _writeDuringRetry = Catch.Exception(() => _database.GetCollection<BsonDocument>("events").InsertOne(new BsonDocument()));
            return Task.CompletedTask;
        });
    }

    async Task Because()
    {
        _firstAttempt = await Catch.Exception(() => _connections.Remove(_database));
        _writeBeforeRetry = Catch.Exception(() => _database.GetCollection<BsonDocument>("events").InsertOne(new BsonDocument()));
        _openBeforeRetry = Catch.Exception(() => _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme"));
        _retry = await Catch.Exception(() => _connections.Remove(_database));
    }

    [Fact] void should_fail_the_first_attempt() => _firstAttempt.ShouldBeOfExactType<MongoConnectionException>();
    [Fact] void should_refuse_a_write_through_the_cached_handle() => _writeBeforeRetry.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_refuse_opening_the_database_again() => _openBeforeRetry.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_keep_refusing_writes_while_the_retry_drops() => _writeDuringRetry.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_drop_on_the_retry() => _retry.ShouldBeNull();
    [Fact] void should_have_tried_the_drop_twice() => _drops.ShouldEqual(2);
}
