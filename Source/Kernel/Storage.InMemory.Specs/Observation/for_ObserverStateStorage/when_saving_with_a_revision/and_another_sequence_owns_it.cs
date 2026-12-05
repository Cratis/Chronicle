// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

public class and_another_sequence_owns_it : Specification
{
    readonly ObserverStateStorage _storage = new();
    readonly KernelObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateRevision _original;
    ObserverStateSaveResult _result;
    VersionedObserverState _claimed;

    async Task Establish() => _original = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;

    async Task Because()
    {
        await _storage.ClaimOwnership("observer", EventSequenceId.Outbox);
        _claimed = await _storage.GetVersioned("observer");
        _result = await _storage.Save(_snapshot, EventSequenceId.Log, _original);
    }

    [Fact] void should_leave_the_revision_unchanged_when_claiming() => _claimed.Revision.ShouldEqual(_original);
    [Fact] void should_refuse_the_stale_owner() => _result.ShouldEqual(ObserverStateSaveResult.OwnedByAnother);
}
