// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

public class and_an_older_wake_fails_after_a_newer_ring : given_a_dormant_reducer
{
    readonly TaskCompletionSource _pendingWake = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _olderWake;

    async Task Establish()
    {
        _observer.RunWatchdogOnce().Returns(_pendingWake.Task, Task.CompletedTask);
        _olderWake = await StartSafetyNetWake();
        _clock.Advance(TimeSpan.FromSeconds(61));
        await Deliver(EventAt(8));
    }

    async Task Because()
    {
        _pendingWake.SetException(new SiloUnavailableException());
        await _olderWake.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await Deliver(EventAt(9));
    }

    [Fact] Task should_keep_the_newer_rings_backoff() => _observer.Received(2).RunWatchdogOnce();
}
