// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

public class and_only_the_timestamps_or_local_snapshot_change : Specification
{
    readonly ObserverStateStorage _storage = new();
    readonly ObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateRevision _revision;
    VersionedObserverState _stored;

    async Task Establish() =>
        _revision = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;

    async Task Because()
    {
        await _storage.SaveRunningStateChangedAt("observer", DateTimeOffset.UnixEpoch, EventSequenceId.Log);
        await _storage.SaveLastSeenAt("observer", DateTimeOffset.UnixEpoch, EventSequenceId.Log);
        _snapshot.CatchingUpPartitions.Add("local-write");
        (await _storage.Get("observer")).InFlightPartitions.Add("local-read");
        _stored = await _storage.GetVersioned("observer");
    }

    [Fact] void should_keep_the_original_revision() => _stored.Revision.ShouldEqual(_revision);
    [Fact] void should_keep_the_saved_catch_up_partitions() => _stored.State.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_keep_the_saved_in_flight_partitions() => _stored.State.InFlightPartitions.ShouldBeEmpty();

    void Destroy() => _storage.Dispose();
}
