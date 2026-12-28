// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_the_read_model_is_removed(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    long _ledgerRows;
    IEnumerable<string> _remaining;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await _sink.Remove(_collection.CollectionNamespace.CollectionName);
        _remaining = await (await _database.ListCollectionNamesAsync()).ToListAsync();
        _ledgerRows = await LedgerRows();
    }

    [Fact] void should_remove_the_read_model() => _remaining.ShouldNotContain(_collection.CollectionNamespace.CollectionName);
    [Fact] void should_forget_what_was_applied() => _ledgerRows.ShouldEqual(0);
}
