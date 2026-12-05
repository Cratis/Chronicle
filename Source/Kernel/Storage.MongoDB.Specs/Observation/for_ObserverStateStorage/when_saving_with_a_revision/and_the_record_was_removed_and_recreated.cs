// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_record_was_removed_and_recreated(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    readonly KernelObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateRevision _original;
    ObserverStateSaveResult _result;
    ObserverStateSaveResult _missing;
    ObserverStateRevision _recreated;

    async Task Establish() => _original = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;

    async Task Because()
    {
        await _storage.Delete("observer");
        _missing = await _storage.Save(_snapshot, EventSequenceId.Log, _original);
        _recreated = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;
        _result = await _storage.Save(_snapshot with { NextEventSequenceNumber = 42 }, EventSequenceId.Log, _original);
    }

    [Fact] void should_not_upsert_the_missing_record() => _missing.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] void should_mint_a_new_revision() => _recreated.ShouldNotEqual(_original);
    [Fact] void should_reject_a_write_from_before_delete() => _result.ShouldEqual(ObserverStateSaveResult.Conflict);
}
