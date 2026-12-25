// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_round_tripping;

public class with_partition_repairs : Specification
{
    static readonly PartitionRepairState _request = new("b", PartitionRepairReason.Requested, PartitionRepairScope.Partition, new(42UL, true, [new("chosen", 2U)]), new(7));

    ObserverStateStorage _storage;
    ObserverState _legacy;
    ObserverState _saved;
    ObserverState _renamed;
    ObserverState _cleared;

    void Establish() => _storage = new();

    async Task Because()
    {
        await Save(new() { Identifier = "legacy" }, ObserverStateRevision.Absent);
        _legacy = await _storage.Get("legacy");

        await Save(new() { Identifier = "observer", PartitionRepairs = [_request] }, ObserverStateRevision.Absent);
        _saved = await _storage.Get("observer");

        await _storage.Rename("observer", "renamed");
        _renamed = await _storage.Get("renamed");

        await Save(_renamed with { PartitionRepairs = null }, (await _storage.GetVersioned("renamed")).Revision);
        _cleared = await _storage.Get("renamed");
    }

    [Fact] void should_leave_legacy_state_without_requests() => _legacy.PartitionRepairs.ShouldBeNull();
    [Fact] void should_keep_the_request() => _saved.PartitionRepairs.Single().ShouldEqual(_request);
    [Fact] void should_keep_the_request_when_renaming() => _renamed.PartitionRepairs.Single().ShouldEqual(_request);
    [Fact] void should_clear_the_requests() => _cleared.PartitionRepairs.ShouldBeNull();

    void Destroy() => _storage.Dispose();

    async Task Save(ObserverState state, ObserverStateRevision revision) =>
        (await _storage.Save(state, Concepts.EventSequences.EventSequenceId.Log, revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
}
