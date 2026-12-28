// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// A reactor that replayed whenever its client returned would repeat its side effects, so nothing is left waiting.
/// </summary>
public class and_it_is_a_reactor : given.an_unsubscribed_projection
{
    ReplayRequestOutcome _outcome;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        await _definitionStorage.WriteStateAsync();
        _storageStats.ResetCounts();
    }

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_refuse_the_replay() => _outcome.ShouldEqual(ReplayRequestOutcome.Refused);
    [Fact] void should_store_nothing() => _storageStats.Writes.ShouldEqual(0);
    [Fact] void should_not_leave_a_replay_waiting() => _stateStorage.State.IsReplaying.ShouldBeFalse();
    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);
}
