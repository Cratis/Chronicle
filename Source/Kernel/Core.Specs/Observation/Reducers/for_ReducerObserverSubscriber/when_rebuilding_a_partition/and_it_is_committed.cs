// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_it_is_committed : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _result;
    ObserverSubscriberResult _again;
    LastHandledPosition _position;

    async Task Because()
    {
        await Fold(EventSequenceNumber.Unavailable, 1, 2);
        await Fold(2UL, 4);
        _result = await Commit(4, _bound);
        _again = await Commit(4, _bound);
        _position = await _sink.GetLastHandledPosition(Partition);
    }

    [Fact] void should_confirm_the_commit() => _result.Rebuild.ShouldEqual(PartitionRebuildAnswer.Committed);
    [Fact] void should_store_the_rebuilt_read_model() => StoredCount.ShouldEqual(3L);
    [Fact] void should_keep_the_encrypted_property_encrypted() => StoredName.ShouldEqual(EncryptedName);
    [Fact] void should_store_the_position_the_rebuild_covers() => _position.ShouldEqual(LastHandledPosition.At(_bound));
    [Fact] void should_not_reduce_the_last_event_again() => _initialStates.Count.ShouldEqual(2);
    [Fact] void should_keep_the_old_read_model_while_reducing() => _storedCountsWhileReducing.TrueForAll(count => count == WrongCount).ShouldBeTrue();
    [Fact] void should_let_go_of_the_rebuild() => _again.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] Task should_notify_once() => Notified(1);
    [Fact] Task should_notify_about_a_modified_read_model() => NotifiedOnceAbout(ReadModelChangeType.Modified);
}
