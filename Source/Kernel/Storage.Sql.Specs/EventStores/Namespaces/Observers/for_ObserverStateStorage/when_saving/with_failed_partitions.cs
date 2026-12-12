// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_saving;

public class with_failed_partitions : given.an_observer_state_storage
{
    FailedPartitions.FailedPartitionStorage _failedPartitionStorage;
    Observation.ObserverState _got;
    IEnumerable<Concepts.Observation.FailedPartition> _tablePartitions;
    int _columnCount;

    async Task Establish()
    {
        _failedPartitionStorage = new(_eventStore, _namespace, _database);
        await _failedPartitionStorage.Save("observer", new() { Partitions = [new() { ObserverId = "observer", Partition = "seeded" }] });
    }

    async Task Because()
    {
        (await _storage.Save(
            new()
            {
                Identifier = "observer",
                FailedPartitions = [new() { ObserverId = "observer", Partition = "p1" }, new() { ObserverId = "observer", Partition = "p2" }],
                FailedPartitionCount = 2
            },
            Concepts.EventSequences.EventSequenceId.Log,
            ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _got = await _storage.Get("observer");
        await using var context = CreateContext();
        ObserverId id = "observer";
        _columnCount = (await context.Observers.AsNoTracking().SingleAsync(o => o.Id == id)).FailedPartitions.Count();
        _tablePartitions = (await _failedPartitionStorage.GetFor(id)).Partitions;
    }

    [Fact] void should_write_an_empty_list() => _columnCount.ShouldEqual(0);
    [Fact] void should_keep_the_count() => _got.FailedPartitionCount.Value.ShouldEqual(2);
    [Fact] void should_not_return_failed_partitions() => _got.FailedPartitions.ShouldBeEmpty();
    [Fact] void should_not_add_to_the_table() => _tablePartitions.Select(p => p.Partition.Value.ToString()).ShouldContainOnly("seeded");
}
