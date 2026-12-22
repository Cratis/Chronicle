// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_this_release_promotes_a_replay_the_previous_one_began(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    const string Revert = "reverted";

    int _afterTheEventTheDocumentIsAt;
    int _afterTheMissingEvent;

    async Task Because()
    {
        var previous = new given.the_previous_release(_otherDatabase, _readModel);
        await Increment("issue-1", 5);
        await previous.BeginReplay();
        await previous.WriteDuringReplay(KeyOf(CounterId), CounterId, 1, 10);
        await _sink.ResumeReplay(ContextRevertingTo(Revert));
        await _sink.EndReplay(ContextRevertingTo(Revert));

        await Increment("issue-1", 10);
        _afterTheEventTheDocumentIsAt = await StoredCount();
        await Increment("issue-1", 20);
        _afterTheMissingEvent = await StoredCount();
    }

    [Fact] void should_apply_the_event_the_document_is_at_again() => _afterTheEventTheDocumentIsAt.ShouldEqual(2);
    [Fact] void should_apply_the_event_the_replay_lacks() => _afterTheMissingEvent.ShouldEqual(3);
}
