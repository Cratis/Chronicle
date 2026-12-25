// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_the_stored_read_model_is_ahead : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        await Fold(EventSequenceNumber.Unavailable, 1);
        _result = await Commit(1, 1UL);
    }

    [Fact] void should_answer_superseded() => _result.Rebuild.ShouldEqual(PartitionRebuildAnswer.Superseded);
    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_leave_the_stored_read_model_unchanged() => StoredCount.ShouldEqual(WrongCount);
    [Fact] Task should_not_notify() => Notified(0);
}
