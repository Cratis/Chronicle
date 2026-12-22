// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_replay_begins_with_positions_from_an_earlier_release(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    long _earlierPositions;

    async Task Because()
    {
        await Increment("issue-1", 5);
        await new given.the_previous_release(_otherDatabase, _readModel).Record(KeyOf("another"), 100);

        await _sink.BeginReplay(ContextRevertingTo("reverted"));
        _earlierPositions = await Ledger.CountDocumentsAsync(Builders<BsonDocument>.Filter.Exists("c", false));
    }

    [Fact] void should_leave_none_for_the_previous_release_to_resume_with() => _earlierPositions.ShouldEqual(0);
}
