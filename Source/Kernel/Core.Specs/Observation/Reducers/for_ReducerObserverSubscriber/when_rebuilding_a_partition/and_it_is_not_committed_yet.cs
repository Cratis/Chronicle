// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_rebuilding_a_partition;

public class and_it_is_not_committed_yet : given.a_partition_with_a_wrong_read_model
{
    ObserverSubscriberResult _first;
    ObserverSubscriberResult _second;

    async Task Because()
    {
        _first = await Fold(EventSequenceNumber.Unavailable, 1, 2);
        _second = await Fold(2UL, 4);
    }

    [Fact] void should_confirm_the_first_batch() => _first.Rebuild.ShouldEqual(PartitionRebuildAnswer.Folded);
    [Fact] void should_confirm_the_second_batch() => _second.Rebuild.ShouldEqual(PartitionRebuildAnswer.Folded);
    [Fact] void should_report_the_last_event() => _second.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)4UL);
    [Fact] void should_start_from_an_empty_read_model() => _initialStates[0].ShouldEqual((0L, null));
    [Fact] void should_continue_from_the_decrypted_result() => _initialStates[1].ShouldEqual((2L, Name));
    [Fact] void should_leave_the_stored_read_model_unchanged() => StoredCount.ShouldEqual(WrongCount);
    [Fact] Task should_not_notify() => Notified(0);
}
