// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// A second removal arrives after the first has dropped the database but while it is still settling its outcome; it
/// shares that outcome instead of dropping again.
/// </summary>
public class and_another_removal_arrives_while_it_settles : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    Task _second;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
        _connections.WhileSettlingRemoval = () =>
        {
            _connections.WhileSettlingRemoval = null;
            _second = _connections.Remove(_database);
        };
    }

    async Task Because()
    {
        await _connections.Remove(_database);
        await _second;
    }

    [Fact] void should_drop_the_database_once() => DropCalls.ShouldEqual(1);
}
