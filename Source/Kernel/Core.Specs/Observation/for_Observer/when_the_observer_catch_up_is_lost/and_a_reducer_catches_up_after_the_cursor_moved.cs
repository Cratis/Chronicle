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
        await CatchUpThePartitionFrom(Started<CatchUpObserverPartitionRequest>()
            .Where(_ => _.Key == _waitingPartition)
            .Select(_ => _.FromSequenceNumber)
            .Distinct()
            .Single());
    }

    [Fact] void should_have_reduced_the_waiting_event_before_the_loss() => _countBeforeTheLoss.ShouldEqual(1L);
    [Fact] void should_start_the_batch_at_or_before_the_reduced_event() => (_batch[0].Context.SequenceNumber <= _waitingEvent).ShouldBeTrue();
    [Fact] void should_end_the_batch_after_the_reduced_event() => (_batch[^1].Context.SequenceNumber > _waitingEvent).ShouldBeTrue();
    [Fact] void should_count_the_reduced_event_again_as_with_an_unmoved_cursor() => _countAfterTheCatchUp.ShouldEqual(CountWithTheReducedEventCountedAgain);
}
