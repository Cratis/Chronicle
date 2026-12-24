// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The failed turn leaves live events held back. The watchdog has to release them when it routes, or the observer would observe
/// while it refuses every live event until another watchdog interval has passed.
/// </summary>
public class when_routing_a_woken_observer_fails_and_nothing_is_left_to_catch_up : given.a_dormant_client_observer
{
    bool _heldBackAfterTheFailure;

    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromException<EventSequenceNumber>(new TimeoutException("The event sequence did not answer")));
        await FinishWake();
        _heldBackAfterTheFailure = await _observer.IsPreparingCatchup();

        _eventSequence.GetTailSequenceNumber().Returns(_ => _tail);
        _log.Clear();
        await RunWatchdogAfter(TimeSpan.Zero);
    }

    [Fact] void should_hold_live_events_back_after_the_failure() => _heldBackAfterTheFailure.ShouldBeTrue();
    [Fact] async Task should_observe() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Observing>();
    [Fact] async Task should_not_hold_live_events_back_any_more() => (await _observer.IsPreparingCatchup()).ShouldBeFalse();
}
