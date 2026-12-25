// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_the_subscriber_does_not_hold_the_rebuild : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _withoutRebuild;
    ObserverSubscriberResult _otherReplay;
    ObserverSubscriberResult _afterGap;
    ObserverSubscriberResult _commitAtAnotherEvent;

    async Task Because()
    {
        _withoutRebuild = await Fold(2UL, 4);
        await Fold(EventSequenceNumber.Unavailable, 1, 2);
        _otherReplay = await FoldForAnotherReplay(2UL, 4);
        _afterGap = await Fold(4UL, 5);
        _commitAtAnotherEvent = await Commit(4, _bound);
    }

    [Fact] void should_answer_lost_when_none_was_started() => _withoutRebuild.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_answer_lost_for_another_replay() => _otherReplay.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_answer_lost_after_a_gap() => _afterGap.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_answer_lost_for_a_commit_at_another_event() => _commitAtAnotherEvent.Rebuild.ShouldEqual(PartitionRebuildAnswer.SessionLost);
    [Fact] void should_only_fold_the_batch_that_started_the_rebuild() => _initialStates.Count.ShouldEqual(1);
    [Fact] void should_leave_the_stored_read_model_unchanged() => StoredCount.ShouldEqual(WrongCount);
}
