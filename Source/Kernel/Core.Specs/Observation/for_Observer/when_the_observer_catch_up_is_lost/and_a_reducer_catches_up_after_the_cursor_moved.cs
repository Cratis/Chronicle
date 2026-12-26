// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_a_reducer_catches_up_after_the_cursor_moved : given.a_waiting_partition_a_reducer_had_already_reduced
{
    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        await ReplayThePartitionFrom(Started<ReplayObserverPartitionRequest>().Single().FromSequenceNumber);
    }

    [Fact] void should_have_reduced_the_waiting_event_before_the_loss() => _countBeforeTheLoss.ShouldEqual(1L);
    [Fact] void should_not_catch_the_partition_up() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_count_every_event_once() => _countAfterTheCatchUp.ShouldEqual(2L);
}
