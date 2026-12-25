// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_partition_repairs(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    KernelObserverState _saved;
    KernelObserverState _cleared;

    async Task Establish() => await Save(new() { Identifier = "observer" }, ObserverStateRevision.Absent);

    async Task Because()
    {
        var stored = await _storage.GetVersioned("observer");
        await Save(stored.State with { PartitionRepairs = [new("a", PartitionRepairReason.Requested, PartitionRepairScope.Partition, null, new(7))] }, stored.Revision);
        stored = await _storage.GetVersioned("observer");
        _saved = stored.State;
        await Save(_saved with { PartitionRepairs = null }, stored.Revision);
        _cleared = await _storage.Get("observer");
    }

    [Fact] void should_store_the_request() => _saved.PartitionRepairs.Single().RequestedAt.Value.ShouldEqual(7UL);
    [Fact] void should_clear_the_request() => _cleared.PartitionRepairs.ShouldBeNull();

    async Task Save(KernelObserverState state, ObserverStateRevision revision) =>
        (await _storage.Save(state, EventSequenceId.Log, revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
}
