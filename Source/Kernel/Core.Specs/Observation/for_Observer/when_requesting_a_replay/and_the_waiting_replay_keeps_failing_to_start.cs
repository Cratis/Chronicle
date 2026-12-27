// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_the_waiting_replay_keeps_failing_to_start : given.a_waiting_replay_that_fails_to_start
{
    readonly List<int> _attemptCounts = [];

    async Task Because()
    {
        var oneTick = TimeSpan.FromTicks(1);
        var initialDelay = ReplayRestartBackoff.InitialDelay;
        foreach (var elapsed in new[] { TimeSpan.Zero, initialDelay - oneTick, oneTick, (initialDelay * 2) - oneTick, oneTick })
        {
            AdvanceTime(elapsed);
            await _observer.RunWatchdogAsync();
            _attemptCounts.Add(StartsSinceSubscribing);
        }
    }

    [Fact] void should_space_out_the_attempts() => _attemptCounts.ToArray().ShouldEqual([1, 1, 2, 2, 3]);
    [Fact] void should_keep_the_replay_waiting() => ObserverJobScope.HasRequestedReplayWaiting(_stateStorage.State).ShouldBeTrue();
}
