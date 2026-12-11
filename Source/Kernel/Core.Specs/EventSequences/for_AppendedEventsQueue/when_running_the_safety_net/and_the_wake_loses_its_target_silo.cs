// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

public class and_the_wake_loses_its_target_silo : given_a_dormant_reducer
{
    Task Establish()
    {
        _observer.RunWatchdogOnce().Returns(Task.FromException(new SiloUnavailableException()), Task.CompletedTask);
        return StartSafetyNetWake().Unwrap();
    }

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromSeconds(10));
        await Deliver(EventAt(8));
    }

    [Fact] Task should_ring_again_on_the_append() => _observer.Received(2).RunWatchdogOnce();
}
