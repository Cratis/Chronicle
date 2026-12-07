// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail.given;

public class an_observer_with_a_persisted_cursor : for_Observer.given.an_observer
{
    protected virtual EventSequenceNumber GrainTail => 80UL;
    protected virtual EventSequenceNumber StorageTail => 80UL;
    protected virtual ObserverRunningState PersistedRunningState => ObserverRunningState.Active;

    protected virtual void ConfigureStorageTail() => _eventSequenceStorage.GetTailSequenceNumber().Returns(StorageTail);

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 101UL, RunningState = PersistedRunningState };
        _eventSequence.GetTailSequenceNumber().Returns(GrainTail);
        ConfigureStorageTail();
        await Crash();
    }
}
