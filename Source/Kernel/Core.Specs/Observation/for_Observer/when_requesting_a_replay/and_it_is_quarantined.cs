// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_it_is_quarantined : for_Observer.given.a_quarantined_observer
{
    ReplayRequestOutcome _outcome;

    void Establish() => _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection };

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] void should_store_the_waiting_replay() => _stateStorage.State.IsReplaying.ShouldBeTrue();
    [Fact] void should_stay_quarantined() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);
    [Fact] void should_not_start_a_replay() => ShouldNotHaveStartedReplay();
}
