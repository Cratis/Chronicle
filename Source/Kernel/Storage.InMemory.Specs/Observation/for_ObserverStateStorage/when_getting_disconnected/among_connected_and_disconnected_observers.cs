// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_getting_disconnected;

public class among_connected_and_disconnected_observers : Specification
{
    static readonly ObserverId _disconnected = "disconnected";
    static readonly ObserverId _active = "active";
    static readonly ObserverId _unknown = "never-stored";

    ObserverStateStorage _storage;
    IEnumerable<ObserverId> _result;

    async Task Establish()
    {
        _storage = new ObserverStateStorage();
        await _storage.Save(ObserverState.Empty with { Identifier = _disconnected, RunningState = ObserverRunningState.Disconnected }, EventSequenceId.Log, ObserverStateRevision.Absent);
        await _storage.Save(ObserverState.Empty with { Identifier = _active, RunningState = ObserverRunningState.Active }, EventSequenceId.Log, ObserverStateRevision.Absent);
    }

    async Task Because() => _result = await _storage.GetDisconnected([_disconnected, _active, _unknown, _disconnected]);

    [Fact] void should_return_only_the_disconnected_one() => _result.ShouldContainOnly(_disconnected);
}
