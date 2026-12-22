// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_the_previous_release_promotes_a_replay_this_one_began(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    const string Revert = "reverted";

    int _afterTheRecordedEvent;
    int _afterTheMissingEvent;

    async Task Because()
    {
        await Increment("issue-1", 5);
        await _sink.BeginReplay(ContextRevertingTo(Revert));
        await Increment("issue-1", 10);
        await new given.the_previous_release(_otherDatabase, _readModel).PromoteReplay(Revert);
        await _sink.EndReplay(ContextRevertingTo(Revert));

        await Increment("issue-1", 10);
        _afterTheRecordedEvent = await StoredCount();
        await Increment("issue-1", 20);
        _afterTheMissingEvent = await StoredCount();
    }

    [Fact] void should_refuse_the_event_the_replay_recorded() => _afterTheRecordedEvent.ShouldEqual(1);
    [Fact] void should_apply_the_event_the_replay_lacks() => _afterTheMissingEvent.ShouldEqual(2);
}
