// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_a_batch_is_delivered_again : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _again;

    async Task Because()
    {
        await Fold(EventSequenceNumber.Unavailable, 1, 2);
        await Fold(2UL, 4);
        _again = await Fold(2UL, 4);
        await Commit(4, _bound);
    }

    [Fact] void should_confirm_it() => _again.Rebuild.ShouldEqual(PartitionRebuildAnswer.Folded);
    [Fact] void should_report_its_last_event() => _again.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)4UL);
    [Fact] void should_fold_each_event_once() => StoredCount.ShouldEqual(3L);
}
