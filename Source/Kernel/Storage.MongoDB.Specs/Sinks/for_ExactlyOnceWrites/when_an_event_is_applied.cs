// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_an_event_is_applied(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    string[] _indexedFields = [];

    async Task Because()
    {
        await Increment("issue-1", 10);

        using var cursor = await _database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger).Indexes.ListAsync();
        var indexes = await cursor.ToListAsync();
        _indexedFields = [.. indexes.SelectMany(index => index["key"].AsBsonDocument.Names)];
    }

    [Fact] void should_index_the_ledger_by_read_model_so_clearing_it_does_not_scan() => _indexedFields.ShouldContain("rm");
}
