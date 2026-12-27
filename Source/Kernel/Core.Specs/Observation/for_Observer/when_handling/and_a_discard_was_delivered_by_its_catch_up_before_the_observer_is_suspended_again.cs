// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The discard notice for event 5 was held by the cursor and its events have been delivered since, so it must not move the cursor back
/// when the observer cannot repair a second time (#7294).
/// </summary>
public class and_a_discard_was_delivered_by_its_catch_up_before_the_observer_is_suspended_again : given.an_observer_with_skip_detection
{
    EventSequenceNumber _cursorAfterNotice;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        _cursorAfterNotice = _stateStorage.State.NextEventSequenceNumber;

        _stateStorage.State = _stateStorage.State with { RunningState = ObserverRunningState.Active };
        EventSequenceDoesNotHaveNextEvent(10UL);
        await _observer.PartitionCaughtUp("Q", 9UL, 9UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([]);

    [Fact] void should_have_held_the_cursor_at_the_discarded_event() => _cursorAfterNotice.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_leave_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
}
