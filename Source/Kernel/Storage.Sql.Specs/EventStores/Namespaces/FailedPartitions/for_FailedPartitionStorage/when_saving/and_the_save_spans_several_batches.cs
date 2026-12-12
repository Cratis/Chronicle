// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;
using Microsoft.EntityFrameworkCore;

using KernelFailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_saving;

public class and_the_save_spans_several_batches : given.a_failed_partition_storage
{
    readonly RecordingCommands _recorder = new();
    Concepts.Observation.FailedPartitions _state;
    KernelFailedPartition[] _live;
    List<FailedPartition> _saved;

    async Task Establish()
    {
        // The domain state keeps at most 100 resolved partitions.
        var resolved = Enumerable.Range(0, 100).Select(index => new KernelFailedPartition { ObserverId = "observer", Partition = $"resolved-{index}" }).ToArray();
        _live = Enumerable.Range(0, 1200).Select(index => new KernelFailedPartition { ObserverId = "observer", Partition = $"live-{index}" }).ToArray();
        await using (var context = CreateContext())
        {
            context.FailedPartitions.AddRange(resolved.Select(partition => partition.ToEntity()));
            await context.SaveChangesAsync();
        }

        _state = new() { Partitions = resolved };
        foreach (var partition in resolved)
        {
            _state.Remove(partition.Partition);
        }
        _state.Partitions = _live;
        _database.Namespace(_eventStore, _namespace)
            .Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(_recorder), () => { }));
    }

    async Task Because()
    {
        await _storage.Save("observer", _state);
        await using var context = CreateContext();
        _saved = await context.FailedPartitions.ToListAsync();
    }

    [Fact] void should_use_at_most_four_commands_for_three_upsert_batches_and_a_delete() => _recorder.Commands.Count.ShouldBeLessThan(5);
    [Fact] void should_keep_exactly_the_live_partition_ids_and_keys() => _saved.Select(row => (row.Id, row.Partition))
        .ShouldContainOnly(_live.Select(partition => (partition.Id.Value, partition.Partition.ToString())).ToArray());
}
