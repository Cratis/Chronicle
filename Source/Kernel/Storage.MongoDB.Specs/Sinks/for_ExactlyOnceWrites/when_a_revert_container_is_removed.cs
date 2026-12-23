// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_revert_container_is_removed(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;
    long _ledgerRows;
    string _revert;
    IEnumerable<string> _remaining;

    async Task Because()
    {
        _revert = $"{_collection.CollectionNamespace.CollectionName}-20260101000000";
        await _database.GetCollection<BsonDocument>(_revert).InsertOneAsync(new BsonDocument("_id", CounterId));
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);

        await _sink.Remove(_revert);
        _remaining = await (await _database.ListCollectionNamesAsync()).ToListAsync();
        _ledgerRows = await LedgerRows();

        await Increment("issue-1", 10);
        _count = await StoredCount();
    }

    [Fact] void should_remove_the_revert_container() => _remaining.ShouldNotContain(_revert);
    [Fact] void should_keep_what_was_applied_to_the_read_model() => _ledgerRows.ShouldEqual(2);
    [Fact] void should_not_apply_a_redelivered_event_again() => _count.ShouldEqual(2);
}
