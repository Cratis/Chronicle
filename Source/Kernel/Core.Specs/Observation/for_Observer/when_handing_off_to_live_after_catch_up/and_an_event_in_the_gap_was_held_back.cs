// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_an_event_in_the_gap_was_held_back : given.a_paged_reactor_catching_up_behind_the_tail
{
    ulong[] _deliveredDuringWalk;

    async Task Establish() => await _observer.RegisterCatchingUpPartitions(_job, null, [], walkingEveryPartition: true);

    async Task Because()
    {
        await Append(11);
        _deliveredDuringWalk = [.. Delivered];
        _log.Add(EventAt(12));
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        _jobsManager.ClearReceivedCalls();
        await Append(13);
    }

    [Fact] void should_hold_the_event_back_during_the_walk() => _deliveredDuringWalk.ShouldBeEmpty();
    [Fact] void should_deliver_every_event_once() => Delivered.ShouldEqual([11UL, 12UL, 13UL]);
    [Fact] void should_not_move_back() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)14UL);
    [Fact] void should_not_repair_the_delivered_event() => ShouldNotHaveStartedARepair();
}
