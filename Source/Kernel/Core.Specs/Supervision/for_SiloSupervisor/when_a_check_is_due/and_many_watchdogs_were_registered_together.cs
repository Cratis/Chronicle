// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Supervision.for_SiloSupervisor.when_a_check_is_due;

public class and_many_watchdogs_were_registered_together : given.a_silo_supervisor
{
    const int Registrations = 10;
    int _checked;
    int _checkedOnFirstTick;

    void Establish()
    {
        for (var index = 0; index < Registrations; index++)
        {
            _supervisor.Register($"observer-{index}", _interval, Counting(() => Interlocked.Increment(ref _checked)), null);
        }

        _clock.Advance(_interval);
    }

    async Task Because()
    {
        await _supervisor.RunDueWatchdogs();
        _checkedOnFirstTick = _checked;
        for (var tick = 1; tick < SiloSupervisor.WatchdogJitterSteps; tick++)
        {
            _clock.Advance(SiloSupervisor.TickEvery);
            await _supervisor.RunDueWatchdogs();
        }
    }

    [Fact] void should_distribute_the_initial_checks_over_multiple_ticks() => (_checkedOnFirstTick > 0 && _checkedOnFirstTick < Registrations).ShouldBeTrue();
    [Fact] void should_run_every_check_by_the_end_of_the_stagger_window() => _checked.ShouldEqual(Registrations);
}
