// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

public class and_nothing_waits_for_the_partition : given.a_partition_with_its_own_catch_up
{
    bool _heldAfterItsReport;
    EventSequenceNumber _cursorBefore;
    EventSequenceNumber _cursorAfterItsReport;

    Task Establish() => StartObserverCatchUp();

    async Task Because()
    {
        _cursorBefore = _stateStorage.State.NextEventSequenceNumber;
        await _observer.PartitionCaughtUp(_waitingPartition, 140UL, 140UL);
        _heldAfterItsReport = IsHeld;
        _cursorAfterItsReport = _stateStorage.State.NextEventSequenceNumber;
        await ConcludeObserverCatchUp();
    }

    [Fact] void should_keep_the_hold_until_the_observer_catch_up_concludes() => _heldAfterItsReport.ShouldBeTrue();
    [Fact] void should_not_move_the_shared_cursor_for_the_partition() => _cursorAfterItsReport.ShouldEqual(_cursorBefore);
    [Fact] void should_release_the_partition_at_the_conclusion() => IsHeld.ShouldBeFalse();
    [Fact] void should_not_catch_up_the_partition_again() => PartitionCaughtUpFrom.ShouldBeEmpty();
}
