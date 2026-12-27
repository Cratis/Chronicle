// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_last_replays_failed_before_a_restart : given.a_replaying_observer_whose_replays_failed
{
    async Task Establish()
    {
        await Reactivate();
        await _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _connectedClient);
        OwesReplay();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => await _observer.RunWatchdogAsync();

    [Fact] async Task should_not_replay_before_the_pause_is_over() => await ShouldHaveStartedReplays(0);
}
