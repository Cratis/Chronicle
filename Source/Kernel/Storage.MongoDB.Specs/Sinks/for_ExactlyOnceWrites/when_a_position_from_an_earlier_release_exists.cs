// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_position_from_an_earlier_release_exists(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Ledger.DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        await new given.the_previous_release(_otherDatabase, _readModel).Record(KeyOf("issue-1"), 10);

        await Increment("issue-1", 10);
        _count = await StoredCount();
    }

    [Fact] void should_not_use_it() => _count.ShouldEqual(2);
}
