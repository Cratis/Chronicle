// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_the_reducer_fails : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _failed;
    ObserverSubscriberResult _next;

    void Establish() => _failsAt = 4UL;

    async Task Because()
    {
        await Fold(EventSequenceNumber.Unavailable, 1, 2);
        _failed = await Fold(2UL, 4);
        _next = await Fold(2UL, 5);
    }

    [Fact] void should_report_the_failure() => _failed.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_answer_that_the_rebuild_is_gone() => _failed.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_not_continue_the_rebuild() => _next.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_leave_the_stored_read_model_unchanged() => StoredCount.ShouldEqual(WrongCount);
}
