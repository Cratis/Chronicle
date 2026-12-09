// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// While a removal waits, the database cannot be opened again through another seed list of the same replica set.
/// </summary>
public class and_it_is_opened_through_another_seed_list_of_its_deployment : two_seed_lists_of_one_replica_set
{
    Exception? _open;

    async Task Because()
    {
        var write = _throughAlias.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_throughSeed);
        _open = Catch.Exception(() => _connections.GetDatabase(StorageConnectionKind.Namespace, "b+es+acme", "b", "acme"));
        _write.SetResult();
        await write;
        await removal;
    }

    [Fact] void should_refuse_opening_it() => _open.ShouldBeOfExactType<ObjectDisposedException>();
}
