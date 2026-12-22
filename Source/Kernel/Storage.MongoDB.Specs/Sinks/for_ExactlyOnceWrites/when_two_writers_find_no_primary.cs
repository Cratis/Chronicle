// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_two_writers_find_no_primary(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    long _documents;
    long _positions;

    async Task Because()
    {
        await Task.WhenAll(Apply("first", 10), Apply("second", 11));
        _documents = await _collection.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        _positions = await LedgerRows();
    }

    [Fact] void should_write_both_documents() => _documents.ShouldEqual(2);
    [Fact] void should_record_both_positions() => _positions.ShouldEqual(2);
}
