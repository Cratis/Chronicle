// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// A namespace removal whose drop is refused before it reaches the server is retried the way the namespace remover
/// does: it reads through the same cached handle first, then drops again.
/// </summary>
public class and_the_drop_is_refused_before_it_is_sent : mongodb_storage_connections
{
    IMongoDatabase _database;
    Exception? _firstAttempt;
    Exception? _readBeforeRetry;
    Exception? _retry;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _client.DropDatabaseAsync("orders+es+acme", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new MongoConnectionPoolPausedException("The connection pool is paused.")), Task.CompletedTask);
    }

    async Task Because()
    {
        _firstAttempt = await Catch.Exception(() => _connections.Remove(_database));
        _readBeforeRetry = await Catch.Exception(() => _database.GetCollection<BsonDocument>("observers").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
        _retry = await Catch.Exception(() => _connections.Remove(_database));
    }

    [Fact] void should_fail_the_first_attempt() => _firstAttempt.ShouldBeOfExactType<MongoConnectionPoolPausedException>();
    [Fact] void should_read_through_the_handle_before_the_retry() => _readBeforeRetry.ShouldBeNull();
    [Fact] void should_drop_on_the_retry() => _retry.ShouldBeNull();
    [Fact] void should_have_tried_the_drop_twice() => _client.ReceivedWithAnyArgs(2).DropDatabaseAsync(default!, default);
}
