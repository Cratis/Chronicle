// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

public class and_the_wake_succeeds_without_a_subscription : given_a_dormant_reducer
{
    Task Establish() => StartSafetyNetWake().Unwrap();

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromSeconds(59));
        await Deliver(EventAt(8));
    }

    [Fact] Task should_keep_the_long_backoff() => _observer.Received(1).RunWatchdogOnce();
}
