// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_newer_save_committed(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    readonly KernelObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateRevision _original;
    ObserverStateSaveResult _result;
    ObserverStateRevision? _current;
    VersionedObserverState _stored;

    async Task Establish() => _original = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;

    async Task Because()
    {
        var retained = await _storage.Save(_snapshot with { CatchingUpPartitions = new HashSet<Key> { "catching-up" }, InFlightPartitions = new HashSet<Key> { "in-flight" } }, EventSequenceId.Log, _original);
        _result = await _storage.Save(_snapshot, EventSequenceId.Log, _original);
        _stored = await _storage.GetVersioned("observer");
        _current = retained.Revision;
    }

    [Fact] void should_reject_the_stale_snapshot() => _result.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] void should_keep_the_winners_revision() => _stored.Revision.ShouldEqual(_current);
    [Fact] void should_keep_the_winners_catch_up() => _stored.State.CatchingUpPartitions.Single().Value.ShouldEqual("catching-up");
    [Fact] void should_keep_the_winners_in_flight_partition() => _stored.State.InFlightPartitions.Single().Value.ShouldEqual("in-flight");
}
