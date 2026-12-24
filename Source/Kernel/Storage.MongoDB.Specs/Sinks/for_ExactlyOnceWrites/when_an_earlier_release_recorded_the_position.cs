// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_an_earlier_release_recorded_the_position(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    BsonDocument _expected;
    BsonDocument _stored;
    int _countAfterRedelivery;
    int _countAfterNextEvent;

    async Task Establish()
    {
        await _collection.InsertOneAsync(new BsonDocument { ["_id"] = CounterId, ["count"] = 1 });
        await Ledger.InsertOneAsync(Position(10));
        _expected = Position(11);
    }

    async Task Because()
    {
        await Increment("issue-1", 10);
        _countAfterRedelivery = await StoredCount();

        await Increment("issue-1", 11);
        _countAfterNextEvent = await StoredCount();
        _stored = await Ledger.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    }

    [Fact] void should_not_apply_the_recorded_event_again() => _countAfterRedelivery.ShouldEqual(1);
    [Fact] void should_apply_the_next_event() => _countAfterNextEvent.ShouldEqual(2);
    [Fact] void should_advance_the_same_position_in_the_same_format() => _stored.ShouldEqual(_expected);

    IMongoCollection<BsonDocument> Ledger => _database.GetCollection<BsonDocument>("__cratis_sink_applied");

    static BsonDocument Position(long sequenceNumber) => new()
    {
        // Written out rather than built from the production code: databases of earlier releases hold these names and this key.
        ["_id"] = "test-exactly-once-counter-read-model/issue-1", ["rm"] = "test-exactly-once-counter-read-model", ["s"] = sequenceNumber
    };
}
