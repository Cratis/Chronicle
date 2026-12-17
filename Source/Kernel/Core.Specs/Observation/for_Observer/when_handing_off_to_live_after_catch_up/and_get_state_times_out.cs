// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_get_state_times_out : given.an_observer_concluding_catch_up_behind_the_tail
{
    bool _returnedBeforeTimeout;
    EventSequenceNumber _next;

    void Establish() => _log.Add(EventAt(11));

    async Task Because()
    {
        await Conclude();
        var getState = _observer.GetState();
        _returnedBeforeTimeout = getState.IsCompleted;
        _clock.Advance(TimeSpan.FromSeconds(10));

        _next = (await getState.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System)).NextEventSequenceNumber;
        await _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_wait_until_timeout() => _returnedBeforeTimeout.ShouldBeFalse();
    [Fact] void should_return_the_current_cursor() => _next.Value.ShouldEqual(11UL);
    [Fact] void should_leave_the_timer_free_to_deliver_the_gap() => _delivered.ShouldEqual(_log);
}
