// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_more_starts_than_slots_are_requested : given.a_start_pacer
{
    bool _waitedBeforeOpen;
    bool _waitedDuringSettle;
    bool _acquired;

    async Task Because()
    {
        var pacer = CreatePacer(2);
        var first = await pacer.Acquire(CancellationToken.None);
        var second = await pacer.Acquire(CancellationToken.None);
        var third = pacer.Acquire(CancellationToken.None);
        _clock.Advance(SettleTime * 2);
        _waitedBeforeOpen = !third.IsCompleted;

        first.Opened();
        second.Opened();
        _clock.Advance(SettleTime / 2);
        _waitedDuringSettle = !third.IsCompleted;
        _clock.Advance(SettleTime / 2);
        (await third.WaitAsync(Deadline, TimeProvider.System)).Return();
        _acquired = true;
    }

    [Fact] void should_hold_the_third_until_a_window_ends() => _acquired.ShouldBeTrue();

    [Fact] void should_not_count_time_before_open_against_the_settle_window()
    {
        _waitedBeforeOpen.ShouldBeTrue();
        _waitedDuringSettle.ShouldBeTrue();
    }
}
