// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_marker_write_stalls : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly for_Observer.given.blockable_observer_state_write _write = new();
    EventSequenceNumber _nextWhileBlocked;
    EventSequenceNumber _nextAfterRelease;
    bool _returnedBeforeTimeout;
    bool _handoffCompletedWhileBlocked;

    public and_the_marker_write_stalls() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish() => _log.Add(EventAt(11));

    async Task Because()
    {
        var limit = TimeSpan.FromSeconds(5);
        await Conclude().WaitAsync(limit, TimeProvider.System);
        _write.Block = true;
        var timer = _silo.TimerRegistry.FireAllAsync();
        try
        {
            await _write.Writing.Task.WaitAsync(limit, TimeProvider.System);
            var getState = _observer.GetState();
            _returnedBeforeTimeout = getState.IsCompleted;
            _clock.Advance(TimeSpan.FromSeconds(10));
            _nextWhileBlocked = (await getState.WaitAsync(limit, TimeProvider.System)).NextEventSequenceNumber;
            _handoffCompletedWhileBlocked = !_observer.HasLiveHandoff || timer.IsCompleted;
        }
        finally
        {
            _write.Block = false;
            _write.Release.SetResult();
        }

        await timer.WaitAsync(limit, TimeProvider.System);

        // The clock has not advanced again: a leaked handoff flag would keep this caller waiting.
        _nextAfterRelease = (await _observer.GetState().WaitAsync(limit, TimeProvider.System)).NextEventSequenceNumber;
    }

    [Fact] void should_wait_for_the_handoff_before_the_timeout() => _returnedBeforeTimeout.ShouldBeFalse();
    [Fact] void should_return_the_current_cursor_when_get_state_times_out() => _nextWhileBlocked.Value.ShouldEqual(11UL);
    [Fact] void should_not_finish_the_handoff_while_the_marker_is_pending() => _handoffCompletedWhileBlocked.ShouldBeFalse();
    [Fact] void should_abandon_at_the_gap_after_the_write_finishes() => _nextAfterRelease.Value.ShouldEqual(11UL);
    [Fact] void should_not_deliver_after_the_handoff_expires() => _delivered.ShouldBeEmpty();
}
