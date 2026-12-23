// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The next observer-wide catch-up starts from the shared cursor, past the waiting event, so its conclusion proves nothing for the partition.
/// </summary>
public class and_another_observer_catch_up_concludes_before_it_is_settled : given.a_partition_waiting_for_the_observer_catch_up
{
    bool _heldAfterTheConclusion;

    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        await LoseTheCatchUpAndRoute();
        await ConcludeAnotherCatchUp();
        _heldAfterTheConclusion = _stateStorage.State.CatchingUpPartitions.Contains(_waitingPartition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_apply_the_conclusion() => _stateStorage.State.LastHandledEventSequenceNumber.Value.ShouldEqual(150UL);
    [Fact] void should_keep_the_hold_when_the_other_catch_up_concludes() => _heldAfterTheConclusion.ShouldBeTrue();
    [Fact] void should_catch_up_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContain(_waitingPartition);
}
