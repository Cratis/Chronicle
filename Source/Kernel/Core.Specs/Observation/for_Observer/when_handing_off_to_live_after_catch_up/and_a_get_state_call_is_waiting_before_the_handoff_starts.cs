// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_get_state_call_is_waiting_before_the_handoff_starts : given.an_observer_concluding_catch_up_behind_the_tail
{
    bool _returnedBeforeTheTimer;
    EventSequenceNumber _next;

    void Establish() => _log.Add(EventAt(11));

    async Task Because()
    {
        await Conclude();
        var getState = _observer.GetState();
        _returnedBeforeTheTimer = getState.IsCompleted;
        await _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _next = (await getState.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System)).NextEventSequenceNumber;
    }

    [Fact] void should_wait_for_the_timer_without_blocking_it() => _returnedBeforeTheTimer.ShouldBeFalse();
    [Fact] void should_return_the_advanced_cursor() => _next.Value.ShouldEqual(12UL);
}
