// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_failed_partition_is_retried_after_later_events(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;

    async Task Because()
    {
        // The partition of issue-1 failed at 5, so the events of the others overtook it.
        await Increment("issue-2", 20);
        await Increment("issue-3", 30);

        // Its retry arrives below what the document has seen, then the retry itself is delivered twice.
        await Increment("issue-1", 5);
        await Increment("issue-1", 5);
        await Increment("issue-1", 6);
        await Increment("issue-1", 6);
        _count = await StoredCount();
    }

    [Fact] void should_apply_the_retried_events() => _count.ShouldEqual(4);
}
