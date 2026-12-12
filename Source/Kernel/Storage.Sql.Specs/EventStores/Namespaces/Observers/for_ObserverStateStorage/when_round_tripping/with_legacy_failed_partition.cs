// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

public class with_legacy_failed_partition : given.an_observer_state_storage
{
    FailedPartitions.FailedPartitionStorage _failedPartitionStorage;
    Observation.ObserverState _got;
    Observation.ObserverState _listed;
    IEnumerable<Concepts.Observation.FailedPartition> _tablePartitions;
    int _columnCount;

    async Task Establish()
    {
        (await _storage.Save(new() { Identifier = "observer" }, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _failedPartitionStorage = new(_eventStore, _namespace, _database);
        await _failedPartitionStorage.Save("observer", new() { Partitions = [new() { ObserverId = "observer", Partition = "partition" }] });
        const string partitions = """
            [{"Id":"11111111-1111-1111-1111-111111111111","Partition":"partition","ObserverId":"observer","Attempts":[{"Occurred":"2026-10-17T12:00:00+00:00","SequenceNumber":42,"Messages":[],"StackTrace":""}],"IsResolved":false}]
            """;
        await using var context = CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE Observers SET FailedPartitions = {partitions}, FailedPartitionCount = 1 WHERE Id = 'observer'");
    }

    async Task Because()
    {
        _got = await _storage.Get("observer");
        _listed = (await _storage.GetAll()).Single();
        (await _storage.Save(_got, Concepts.EventSequences.EventSequenceId.Log, (await _storage.GetVersioned("observer")).Revision)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await using var context = CreateContext();
        ObserverId id = "observer";
        _columnCount = (await context.Observers.AsNoTracking().SingleAsync(o => o.Id == id)).FailedPartitions.Count();
        _tablePartitions = (await _failedPartitionStorage.GetFor(id)).Partitions;
    }

    [Fact] void should_not_return_the_legacy_copy() => _got.FailedPartitions.ShouldBeEmpty();
    [Fact] void should_not_list_the_legacy_copy() => _listed.FailedPartitions.ShouldBeEmpty();
    [Fact] void should_keep_the_failed_partition_count() => (_got.FailedPartitionCount.Value, _listed.FailedPartitionCount.Value).ShouldEqual((1, 1));
    [Fact] void should_clear_the_legacy_copy_on_save() => _columnCount.ShouldEqual(0);
    [Fact] void should_keep_the_failed_partition_in_its_table() => _tablePartitions.Select(p => p.Partition.Value.ToString()).ShouldContainOnly("partition");
}
