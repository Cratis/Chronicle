// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_nothing_waits_for_the_partition : given.a_partition_waiting_for_the_observer_catch_up
{
    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        HandleTheWaitingEventBeforeTheLoss();
    }

    Task Because() => LoseTheCatchUpAndRestart();

    [Fact] void should_not_catch_up_the_partition() => CatchUpsStartedFrom.ShouldBeEmpty();
    [Fact] void should_release_the_partition() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_waitingPartition);
    [Fact] void should_not_fail_the_partition() => _failedPartitionsStorage.State.IsFailed(_waitingPartition).ShouldBeFalse();
}
