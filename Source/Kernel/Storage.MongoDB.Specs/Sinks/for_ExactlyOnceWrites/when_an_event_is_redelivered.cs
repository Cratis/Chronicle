// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_an_event_is_redelivered(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);

        // A restart delivers the same slice again.
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] void should_count_each_event_once() => _count.ShouldEqual(2);
}
