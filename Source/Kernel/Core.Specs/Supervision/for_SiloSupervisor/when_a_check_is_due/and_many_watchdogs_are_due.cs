// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Supervision.for_SiloSupervisor.when_a_check_is_due;

public class and_many_watchdogs_are_due : given.a_silo_supervisor
{
    const int Registrations = SiloSupervisor.WatchdogConcurrency + 5;
    readonly TaskCompletionSource<TimeSpan?> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentBag<int> _checked = [];
    int _dispatchedWhileAllSlotsWereFree;
    int _dispatchedWhileAllSlotsWereTaken;

    void Establish()
    {
        for (var index = 0; index < Registrations; index++)
        {
            var registration = index;
            _supervisor.Register(
                $"observer-{index}",
                _interval,
                () =>
                {
                    _checked.Add(registration);
                    return _release.Task;
                },
                null);
        }

        _clock.Advance(_interval + (SiloSupervisor.TickEvery * SiloSupervisor.WatchdogJitterSteps));
    }

    async Task Because()
    {
        var first = _supervisor.Tick(CancellationToken.None);
        _dispatchedWhileAllSlotsWereFree = first.Length;
        _clock.Advance(SiloSupervisor.TickEvery);
        var second = _supervisor.Tick(CancellationToken.None);
        _dispatchedWhileAllSlotsWereTaken = second.Length;
        _release.SetResult(null);
        await Task.WhenAll(first.Concat(second));
        _clock.Advance(_interval);
        await _supervisor.RunDueWatchdogs();
    }

    [Fact] void should_fill_only_the_available_slots() => _dispatchedWhileAllSlotsWereFree.ShouldEqual(SiloSupervisor.WatchdogConcurrency);
    [Fact] void should_not_dispatch_more_while_the_checks_are_running() => _dispatchedWhileAllSlotsWereTaken.ShouldEqual(0);
    [Fact] void should_dispatch_the_deferred_watchdogs_when_slots_are_free() => _checked.Distinct().Count().ShouldEqual(Registrations);
}
