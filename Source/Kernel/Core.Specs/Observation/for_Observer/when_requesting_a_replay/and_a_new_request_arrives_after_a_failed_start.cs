// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_a_new_request_arrives_after_a_failed_start : given.a_waiting_replay_that_fails_to_start
{
    async Task Establish()
    {
        await _observer.RunWatchdogAsync();
        await _observer.RequestReplay();
    }

    Task Because() => _observer.RunWatchdogAsync();

    [Fact] void should_attempt_the_new_request_without_waiting_for_the_delay() => StartsSinceSubscribing.ShouldEqual(2);
}
