// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Microsoft.EntityFrameworkCore;

using KernelFailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_saving;

public class with_resolutions_and_live_partitions : given.a_failed_partition_storage
{
    Concepts.Observation.FailedPartitions _state;
    FailedPartition[] _expected;
    List<FailedPartition> _saved;

    async Task Establish()
    {
        var resolved = new KernelFailedPartition { ObserverId = "observer", Partition = "resolved" };
        var missing = new KernelFailedPartition { ObserverId = "observer", Partition = "missing" };
        var existing = new KernelFailedPartition
        {
            ObserverId = "observer",
            Partition = "existing",
            Attempts = [new() { SequenceNumber = 42, Messages = ["first failure"] }]
        };
        var unrelated = new KernelFailedPartition { ObserverId = "another-observer", Partition = "resolved" }.ToEntity();
        await using (var context = CreateContext())
        {
            context.FailedPartitions.AddRange(resolved.ToEntity(), existing.ToEntity(), unrelated);
            await context.SaveChangesAsync();
        }

        _state = new() { Partitions = [resolved, missing] };
        _state.Remove(resolved.Partition);
        _state.Remove(missing.Partition);
        existing.AddAttempt(new() { SequenceNumber = 50, Kind = FailureKind.Handling, Messages = ["couldn't process {order}"] });
        existing.RecoveryCursor = new(42, FailedPartitionRecoveryMode.Live, null);
        var inserted = new KernelFailedPartition
        {
            ObserverId = "observer",
            Partition = "customer's order",
            Attempts = [new() { SequenceNumber = 60 }]
        };
        _state.Partitions = [existing, inserted];
        _expected = [existing.ToEntity(), inserted.ToEntity(), unrelated];
    }

    async Task Because()
    {
        await _storage.Save("observer", _state);
        await using var context = CreateContext();
        _saved = await context.FailedPartitions.ToListAsync();
    }

    [Fact] void should_keep_only_the_expected_rows_with_their_full_state() =>
        _saved.OrderBy(row => row.Id).Select(PersistedValues).ShouldEqual(_expected.OrderBy(row => row.Id).Select(PersistedValues));

    static (Guid Id, string Partition, string ObserverId, bool IsResolved, string StateJson) PersistedValues(FailedPartition row) =>
        (row.Id, row.Partition, row.ObserverId, row.IsResolved, row.StateJson);
}
