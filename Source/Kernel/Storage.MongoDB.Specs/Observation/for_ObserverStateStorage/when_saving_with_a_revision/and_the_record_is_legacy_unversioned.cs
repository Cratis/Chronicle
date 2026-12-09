// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_record_is_legacy_unversioned(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    ObserverStateSaveResult _absentRefusal;
    ObserverStateSaveResult _accepted;
    ObserverStateSaveResult _rejected;
    VersionedObserverState _legacy;

    Task Establish() => _collection.InsertOneAsync(new() { Id = "observer" });

    async Task Because()
    {
        var snapshot = new Chronicle.Storage.Observation.ObserverState { Identifier = "observer", NextEventSequenceNumber = 7 };
        _absentRefusal = await _storage.Save(snapshot, EventSequenceId.Log, ObserverStateRevision.Absent);
        _legacy = await _storage.GetVersioned("observer");
        _accepted = await _storage.Save(_legacy.State, EventSequenceId.Log, ObserverStateRevision.Unversioned);
        _rejected = await _storage.Save(_legacy.State, EventSequenceId.Log, ObserverStateRevision.Unversioned);
    }

    [Fact] void should_not_treat_a_legacy_record_as_absent() => _absentRefusal.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] void should_read_the_legacy_revision() => _legacy.Revision.ShouldEqual(ObserverStateRevision.Unversioned);
    [Fact] void should_save_once() => _accepted.Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
    [Fact] void should_reject_the_second_legacy_snapshot() => _rejected.ShouldEqual(ObserverStateSaveResult.Conflict);
}
