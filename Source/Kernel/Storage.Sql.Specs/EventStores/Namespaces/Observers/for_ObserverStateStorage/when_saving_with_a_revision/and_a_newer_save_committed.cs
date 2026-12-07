// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving_with_a_revision;

public class and_a_newer_save_committed : given.an_observer_state_storage
{
    readonly KernelObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateRevision _original;
    ObserverStateSaveResult _result;
    ObserverStateRevision? _current;
    VersionedObserverState _stored;

    async Task Establish() => _original = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;

    async Task Because()
    {
        var newer = _snapshot with
        {
            CatchingUpPartitions = new HashSet<Key> { "catching-up" },
            ReplayingPartitions = new HashSet<Key> { "replaying" },
            FailedPartitions = [new() { ObserverId = "observer", Partition = "failed" }],
            NextEventSequenceNumber = 42
        };
        var retained = await _storage.Save(newer, EventSequenceId.Log, _original);
        _result = await _storage.Save(_snapshot, EventSequenceId.Log, _original);
        _stored = await _storage.GetVersioned("observer");
        _current = retained.Revision;
    }

    [Fact] void should_reject_the_stale_snapshot() => _result.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] void should_keep_the_winners_revision() => _stored.Revision.ShouldEqual(_current);
    [Fact] void should_keep_the_winners_catch_up() => _stored.State.CatchingUpPartitions.Single().Value.ShouldEqual("catching-up");
    [Fact] void should_keep_the_winners_replaying_partition() => _stored.State.ReplayingPartitions.Single().Value.ShouldEqual("replaying");
    [Fact] void should_keep_the_winners_failed_partition() => _stored.State.FailedPartitions.Single().Partition.Value.ShouldEqual("failed");
    [Fact] void should_keep_the_winners_position() => _stored.State.NextEventSequenceNumber.Value.ShouldEqual(42UL);
}
