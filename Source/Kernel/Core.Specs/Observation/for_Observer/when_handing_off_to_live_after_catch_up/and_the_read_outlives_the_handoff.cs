// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_read_outlives_the_handoff : given.an_observer_with_a_pending_live_gap_read
{
    EventSequenceNumber _next;

    async Task Because()
    {
        await Conclude();
        var timer = _silo.TimerRegistry.FireAllAsync();
        await _reading.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await timer.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _readResult.SetResult(await ReadFromLog(11UL, 11UL));

        _next = (await _observer.GetState()).NextEventSequenceNumber;
    }

    [Fact] void should_not_deliver_the_expired_read() => _delivered.ShouldBeEmpty();
    [Fact] void should_not_advance_past_the_gap() => _next.Value.ShouldEqual(11UL);
}
