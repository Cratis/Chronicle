// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// Ownership moves as the request is being stored, so the write is given up without failing the caller's turn.
/// </summary>
public class and_the_waiting_replay_is_not_written : for_Observer.given.an_observer_with_controlled_persistence
{
    ReplayRequestOutcome _outcome;
    bool _replaying;

    async Task Establish()
    {
        _definition.State = _definition.State with { Type = ObserverType.Projection, IsReplayable = true };
        await _observer.Unsubscribe();
    }

    async Task Because()
    {
        _writes.BeforeWrite = () =>
        {
            _definition.State = _definition.State with { EventSequenceId = "other-sequence" };
            return Task.FromException(new ObserverKeyDoesNotMatchDefinition(_observerKey, "other-sequence"));
        };
        _outcome = await _observer.RequestReplay();
        _replaying = (await _observer.GetState()).IsReplaying;
    }

    [Fact] void should_not_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Refused);
    [Fact] void should_not_keep_a_waiting_replay_in_memory() => _replaying.ShouldBeFalse();
    [Fact] void should_not_store_a_waiting_replay() => _writes.PersistedState.IsReplaying.ShouldBeFalse();
}
