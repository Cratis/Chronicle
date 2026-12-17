// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_get_state_is_called_while_the_handoff_is_pending : given.an_observer_with_a_pending_live_gap_read
{
    bool _returnedBeforeTheRead;
    EventSequenceNumber _next;

    async Task Because()
    {
        await Conclude();
        var timer = _silo.TimerRegistry.FireAllAsync();
        await _reading.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        var getState = _observer.GetState();
        _returnedBeforeTheRead = getState.IsCompleted;
        _readResult.SetResult(await ReadFromLog(11UL, 11UL));

        await timer.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _next = (await getState.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System)).NextEventSequenceNumber;
    }

    [Fact] void should_wait_for_the_handoff() => _returnedBeforeTheRead.ShouldBeFalse();
    [Fact] void should_return_the_advanced_cursor() => _next.Value.ShouldEqual(12UL);
}
