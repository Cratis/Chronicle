// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_the_database_is_acquired_during_removal : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    Exception? _acquiredDuringRemoval;
    IMongoDatabase? _acquiredAfterRemoval;

    void Establish() => _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");

    async Task Because()
    {
        var write = _database.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_database);
        _acquiredDuringRemoval = Catch.Exception(() => _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme"));
        _write.SetResult();
        await write;
        await removal;
        _acquiredAfterRemoval = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    [Fact] void should_refuse_to_open_the_database_during_removal() => _acquiredDuringRemoval.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_open_the_database_again_after_removal() => _acquiredAfterRemoval.ShouldNotBeNull();
}
