// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_a_waiting_handler_stops : given.a_start_pacer
{
    Exception? _error;
    bool _nextWaited;
    bool _laterWaited;

    async Task Because()
    {
        var pacer = CreatePacer(1);
        using var running = new CancellationTokenSource();
        using var waiting = new CancellationTokenSource();
        var opened = await pacer.Acquire(running.Token);
        opened.Opened();
        var cancelled = pacer.Acquire(waiting.Token);
        var next = pacer.Acquire(CancellationToken.None);
        await waiting.CancelAsync();
        _error = await Catch.Exception(() => cancelled.WaitAsync(Deadline, TimeProvider.System));
        _nextWaited = !next.IsCompleted;

        await running.CancelAsync();
        var nextLease = await next.WaitAsync(Deadline, TimeProvider.System);
        _clock.Advance(SettleTime);
        var later = pacer.Acquire(CancellationToken.None);
        _laterWaited = !later.IsCompleted;
        nextLease.Return();
        (await later.WaitAsync(Deadline, TimeProvider.System)).Return();
    }

    [Fact] void should_cancel_the_waiting_handler_without_freeing_a_slot()
    {
        _error.ShouldBeOfExactType<TaskCanceledException>();
        _nextWaited.ShouldBeTrue();
    }

    [Fact] void should_free_only_one_slot_when_the_running_handler_stops() => _laterWaited.ShouldBeTrue();
}
