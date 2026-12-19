// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_the_read_model_is_rebuilt(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;
    long _rowsAfterRebuild;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);

        await _sink.PrepareInitialRun();
        _rowsAfterRebuild = await LedgerRows();

        // The rebuild folds the same events again into the emptied read model.
        await Increment("issue-1", 10);
        await Increment("issue-2", 11);
        _count = await StoredCount();
    }

    [Fact] void should_forget_what_was_applied() => _rowsAfterRebuild.ShouldEqual(0);
    [Fact] void should_apply_the_events_again() => _count.ShouldEqual(2);
}
