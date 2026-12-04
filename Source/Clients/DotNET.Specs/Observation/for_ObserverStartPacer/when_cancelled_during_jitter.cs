// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer;

public class when_cancelled_during_jitter : given.a_start_pacer
{
    Exception? _error;
    bool _grantedNext;
    bool _grantedAfterQueue;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var jitter = TimeSpan.FromMilliseconds(100);
        var pacer = CreatePacer(1, jitter);
        var first = await pacer.Acquire(CancellationToken.None);
        var cancelled = pacer.Acquire(cancellation.Token);
        var next = pacer.Acquire(CancellationToken.None);
        first.Return();
        await _clock.WaitForTimer();
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => cancelled.WaitAsync(Deadline, TimeProvider.System));

        await _clock.WaitForTimer();
        _clock.Advance(jitter);
        var lease = await next.WaitAsync(Deadline, TimeProvider.System);
        _grantedNext = true;
        lease.Return();
        (await pacer.Acquire(CancellationToken.None).WaitAsync(Deadline, TimeProvider.System)).Return();
        _grantedAfterQueue = true;
    }

    [Fact] void should_return_the_permit()
    {
        _error.ShouldBeOfExactType<TaskCanceledException>();
        _grantedAfterQueue.ShouldBeTrue();
    }

    [Fact] void should_grant_the_next_waiter() => _grantedNext.ShouldBeTrue();
}
