// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_a_pending_write;

/// <summary>
/// The pending write completes from a release callback, after the release decided the handle has to retire but before
/// it would have scheduled the retirement; the handle must still be forgotten once drained.
/// </summary>
public class and_the_write_completes_while_release_callbacks_run : a_namespace_with_a_paused_write
{
    TaskCompletionSource _inlineWrite;
    IMongoDatabase _database;
    Task _pending;

    void Establish()
    {
        // Continuations run inline, so completing the write ends its admission inside the release callback.
        _inlineWrite = new();
        _events.InsertOneAsync(Arg.Any<BsonDocument>(), Arg.Any<InsertOneOptions>(), Arg.Any<CancellationToken>()).Returns(_inlineWrite.Task);
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
        _pending = _database.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        ((ReleasableMongoDatabase)_database).Release.Lifetime.Register(_inlineWrite.SetResult);
    }

    async Task Because()
    {
        _connections.Release(_database);
        await _pending;
        await _connections.WhenRetired().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_not_keep_the_drained_handle_retiring() => _connections.RetiringCount.ShouldEqual(0);
}
