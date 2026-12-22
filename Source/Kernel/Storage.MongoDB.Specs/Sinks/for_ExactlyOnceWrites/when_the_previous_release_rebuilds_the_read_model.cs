// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_the_previous_release_rebuilds_the_read_model(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await new given.the_previous_release(_otherDatabase, _readModel).Rebuild();

        await Increment("issue-1", 10);
        _count = await StoredCount();
    }

    [Fact] void should_apply_the_redelivered_event() => _count.ShouldEqual(1);
}
