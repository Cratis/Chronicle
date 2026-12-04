// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_non_sequence_unique_index_is_violated(ReplicaSetMongoDBFixture fixture) : given.a_replica_set_event_sequence_storage(fixture)
{
    static readonly EventSourceId _source = "unrelated value containing index: _id_ dup key: text";
    Exception _error;

    async Task Establish()
    {
        await _collection.Indexes.CreateOneAsync(new CreateIndexModel<Event>(Builders<Event>.IndexKeys.Ascending(item => item.EventSourceId), new CreateIndexOptions { Unique = true, Name = "unrelated_unique" }));
        await _storage.AppendMany([EventAt(0) with { EventSourceId = _source }]);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _storage.AppendMany([EventAt(1), EventAt(2) with { EventSourceId = _source }]));
    }

    [Fact] void should_surface_the_unique_violation_as_not_committed() => _error.ShouldBeOfExactType<EventsNotCommitted>();
    [Fact] void should_carry_the_driver_error() => _error.InnerException.ShouldBeOfExactType<MongoBulkWriteException<Event>>();
    [Fact] async Task should_not_commit_any_attempted_event() => (await _storage.GetTailSequenceNumber()).ShouldEqual(EventSequenceNumber.First);
}
