// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_a_reducer_is_not_subscribed : given.an_unsubscribed_projection
{
    ReplayRequestOutcome _outcome;
    bool _storedAsWaiting;
    int _startedBeforeSubscribing;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer };
        await _definitionStorage.WriteStateAsync();
        _storageStats.ResetCounts();
    }

    async Task Because()
    {
        _outcome = await _observer.RequestReplay();
        _storedAsWaiting = _stateStorage.State.IsReplaying;
        _startedBeforeSubscribing = StartedReplays;
        await Subscribe();
    }

    [Fact] void should_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] void should_store_the_waiting_replay() => _storedAsWaiting.ShouldBeTrue();
    [Fact] void should_not_start_a_replay_without_a_subscriber() => _startedBeforeSubscribing.ShouldEqual(0);
    [Fact] void should_start_exactly_one_replay_once_subscribed() => StartedReplays.ShouldEqual(1);
}
