// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_last_replays_failed_before_a_restart : given.a_replaying_observer_whose_replays_failed
{
    async Task Establish()
    {
        await Reactivate();

        // The restarted silo has to find the client connected, or the watchdog unsubscribes the observer instead.
        _silo.AddProbe(_ => _connectedClientsGrain);
        await _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _connectedClient);
        OwesReplay();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => await _observer.RunWatchdogAsync();

    [Fact] async Task should_not_replay_before_the_pause_is_over() => await ShouldHaveStartedReplays(0);
    [Fact] void should_tell_when_the_next_replay_starts() => Errors.Count(_ => _.Contains(_nextReplay.ToString("u", CultureInfo.InvariantCulture))).ShouldEqual(1);
}
