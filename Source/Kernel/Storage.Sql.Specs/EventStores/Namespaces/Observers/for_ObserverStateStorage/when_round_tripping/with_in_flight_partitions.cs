// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

public class with_in_flight_partitions : given.an_observer_state_storage
{
    FailedPartitions.FailedPartitionStorage _failedPartitionStorage;
    Concepts.Observation.FailedPartitions _failures;
    KernelObserverState _saved;
    KernelObserverState _renamed;
    KernelObserverState _remaining;
    KernelObserverState _cleared;

    async Task Establish()
    {
        _failedPartitionStorage = new(_eventStore, _namespace, _database);
        await _failedPartitionStorage.Save("observer", new() { Partitions = [new() { ObserverId = "observer", Partition = "a" }] });
    }

    async Task Because()
    {
        (await _storage.Save(
            new()
            {
                Identifier = "observer",
                InFlightPartitions = new HashSet<Key> { "a", "b" },
                CatchingUpPartitions = new HashSet<Key> { "a" },
                ReplayingPartitions = new HashSet<Key> { "b" },
                LastHandledEventSequenceNumber = 41
            },
            EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get("observer");
        _failures = await _failedPartitionStorage.GetFor("observer");

        await _storage.Rename("observer", "renamed");
        _renamed = await _storage.Get("renamed");

        (await _storage.Save(
            _renamed with { InFlightPartitions = new HashSet<Key> { "b" } },
            EventSequenceId.Log,
            (await _storage.GetVersioned("renamed")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _remaining = await _storage.Get("renamed");

        (await _storage.Save(
            _remaining with { InFlightPartitions = new HashSet<Key>() },
            EventSequenceId.Log,
            (await _storage.GetVersioned("renamed")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _cleared = await _storage.Get("renamed");
    }

    [Fact] void should_return_both_marked_partitions() => _saved.InFlightPartitions.ShouldContainOnly((Key)"a", (Key)"b");
    [Fact] void should_reload_a_marker_equal_to_the_catching_up_partition() => _saved.CatchingUpPartitions.Contains(_saved.InFlightPartitions.Single(k => k.ToString() == "a")).ShouldBeTrue();
    [Fact] void should_reload_a_marker_equal_to_the_replaying_partition() => _saved.ReplayingPartitions.Contains(_saved.InFlightPartitions.Single(k => k.ToString() == "b")).ShouldBeTrue();
    [Fact] void should_reload_a_marker_the_failure_state_recognises() => _failures.IsFailed(_saved.InFlightPartitions.Single(k => k.ToString() == "a")).ShouldBeTrue();
    [Fact] void should_keep_the_markers_after_rename() => _renamed.InFlightPartitions.ShouldContainOnly((Key)"a", (Key)"b");
    [Fact] void should_return_only_the_remaining_partition() => _remaining.InFlightPartitions.ShouldContainOnly((Key)"b");
    [Fact] void should_return_no_partition_after_the_last_is_cleared() => _cleared.InFlightPartitions.ShouldBeEmpty();
    [Fact] void should_keep_the_cursor() => _cleared.LastHandledEventSequenceNumber.Value.ShouldEqual(41UL);
}
