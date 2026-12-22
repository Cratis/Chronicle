// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_a_cursor_is_still_opening : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    TaskCompletionSource<IAsyncCursor<BsonDocument>> _open;
    int _dropsWhileOpening;

    void Establish()
    {
        _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _events.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>()).Returns(_open.Task);
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    async Task Because()
    {
        var opening = _database.GetCollection<BsonDocument>("events").FindAsync<BsonDocument>(FilterDefinition<BsonDocument>.Empty);
        var removal = _connections.Remove(_database);
        _dropsWhileOpening = DropCalls;
        _open.SetResult(Substitute.For<IAsyncCursor<BsonDocument>>());
        await opening;
        await removal;
    }

    [Fact] void should_not_drop_while_the_cursor_is_opening() => _dropsWhileOpening.ShouldEqual(0);
    [Fact] void should_drop_once_the_cursor_is_open() => DropCalls.ShouldEqual(1);
}
