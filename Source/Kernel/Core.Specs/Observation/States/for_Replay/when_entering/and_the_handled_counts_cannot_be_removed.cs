// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.States.for_Replay.when_entering;

public class and_the_handled_counts_cannot_be_removed : given.a_replay_state
{
    void Establish() => _storage
        .GetEventStore(Arg.Any<EventStoreName>())
        .GetNamespace(Arg.Any<EventStoreNamespaceName>())
        .ObserverHandledCounts
        .RemoveAllFor(Arg.Any<ObserverId>())
        .Returns(Task.FromException(new TimeoutException()));

    async Task Because() => _resultingStoredState = await _state.OnEnter(_storedState);

    [Fact] void should_still_record_that_the_observer_is_replaying() => _resultingStoredState.IsReplaying.ShouldBeTrue();
}
