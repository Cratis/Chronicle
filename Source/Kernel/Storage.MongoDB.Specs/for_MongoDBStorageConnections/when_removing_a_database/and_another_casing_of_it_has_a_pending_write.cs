// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// A handle asked for by another casing resolves to the same physical database, so its admitted write holds the drop.
/// </summary>
public class and_another_casing_of_it_has_a_pending_write : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    IMongoDatabase _alias;
    int _dropsWhilePending;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
        _alias = _connections.GetDatabase(StorageConnectionKind.Namespace, "Orders+es+Acme", "Orders", "Acme");
    }

    async Task Because()
    {
        var write = _alias.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_database);
        _dropsWhilePending = DropCalls;
        _write.SetResult();
        await write;
        await removal;
    }

    [Fact] void should_open_the_same_physical_database() => _alias.DatabaseNamespace.DatabaseName.ShouldEqual(DatabaseName);
    [Fact] void should_not_drop_while_the_write_is_pending() => _dropsWhilePending.ShouldEqual(0);
    [Fact] void should_drop_once_after_the_write_completes() => DropCalls.ShouldEqual(1);
}
