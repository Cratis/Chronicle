// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

/// <summary>
/// A write admitted through one seed list of a replica set keeps a removal through another seed list of the same
/// replica set from dropping the database.
/// </summary>
public class and_another_seed_list_of_its_deployment_has_a_pending_write : two_seed_lists_of_one_replica_set
{
    int _dropsWhilePending;

    async Task Because()
    {
        var write = _throughAlias.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument());
        var removal = _connections.Remove(_throughSeed);
        _dropsWhilePending = Drops;
        _write.SetResult();
        await write;
        await removal;
    }

    [Fact] void should_not_drop_while_the_write_is_pending() => _dropsWhilePending.ShouldEqual(0);
    [Fact] void should_drop_once_after_the_write_completes() => Drops.ShouldEqual(1);
}
