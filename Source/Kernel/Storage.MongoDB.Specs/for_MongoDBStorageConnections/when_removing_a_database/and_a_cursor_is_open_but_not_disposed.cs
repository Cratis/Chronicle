// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_a_cursor_is_open_but_not_disposed : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    IAsyncCursor<BsonDocument> _cursor;

    void Establish()
    {
        _cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        _events.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(_cursor));
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    async Task Because()
    {
        await _database.GetCollection<BsonDocument>("events").FindAsync<BsonDocument>(FilterDefinition<BsonDocument>.Empty);
        await _connections.Remove(_database);
    }

    [Fact] void should_drop_the_database() => DropCalls.ShouldEqual(1);
}
