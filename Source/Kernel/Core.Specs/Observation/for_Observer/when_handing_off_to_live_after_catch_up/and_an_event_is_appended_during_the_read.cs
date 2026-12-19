// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_an_event_is_appended_during_the_read : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish()
    {
        _log.Add(EventAt(11));
        _read = (from, through) =>
        {
            _log.Add(EventAt(12));
            return ReadFromLog(from, through);
        };
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.Handle("p", _log);
    }

    [Fact] void should_deliver_the_new_event_after_the_gap_and_ignore_the_duplicate() => _delivered.ShouldEqual(_log);
}
