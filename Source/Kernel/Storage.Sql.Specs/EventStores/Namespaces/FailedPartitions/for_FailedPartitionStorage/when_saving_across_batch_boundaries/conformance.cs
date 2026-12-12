// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.EntityFrameworkCore;

using KernelFailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_saving_across_batch_boundaries;

public abstract class conformance(Func<Task<string>> createDatabase, Func<string, Task> dropDatabase) : Specification
{
    static readonly ObserverId _observerId = "observer";
    string _connectionString;
    FailedPartitionStorage _storage;
    Concepts.Observation.FailedPartitions _state;
    FailedPartition[] _expected;
    FailedPartition[] _saved;

    protected virtual Task Migrate(NamespaceDbContext context) => Task.CompletedTask;

    async Task Establish()
    {
        _connectionString = await createDatabase();
        var resolved = new[] { Failure("resolved-1"), Failure("resolved-2") };
        var updated = new[] { Failure("existing-1"), Failure("existing-2") };
        await using (var context = CreateContext())
        {
            await Migrate(context);
            context.FailedPartitions.AddRange(resolved.Concat(updated).Select(partition => partition.ToEntity()));
            await context.SaveChangesAsync();
        }

        _state = new() { Partitions = resolved };
        foreach (var partition in resolved)
        {
            _state.Remove(partition.Partition);
        }
        foreach (var partition in updated)
        {
            partition.AddAttempt(new() { SequenceNumber = 50, Kind = FailureKind.Handling, Messages = ["couldn't process {order}"] });
            partition.RecoveryCursor = new(42, FailedPartitionRecoveryMode.Live, null);
        }

        // Both the full batch and the trailing batch contain an insert and an update.
        _state.Partitions = [updated[0], .. Enumerable.Range(0, 399).Select(index => Failure($"new-{index}")), updated[1], Failure("customer's order")];
        _expected = _state.Partitions.Select(partition => partition.ToEntity()).OrderBy(row => row.Id).ToArray();
        var database = Substitute.For<IDatabase>();
        database.Namespace(EventStoreName.System, EventStoreNamespaceName.Default)
            .Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(), static () => { }));
        _storage = new(EventStoreName.System, EventStoreNamespaceName.Default, database);
    }

    async Task Because()
    {
        await _storage.Save(_observerId, _state);
        await using var context = CreateContext();
        var rows = await context.FailedPartitions.ToArrayAsync();
        _saved = rows.OrderBy(row => row.Id).ToArray();
    }

    [Fact] public void should_persist_exactly_the_live_partitions_and_their_full_state()
    {
        _saved.Select(KeyColumns).ShouldEqual(_expected.Select(KeyColumns));

        // PostgreSQL jsonb normalizes formatting and property order, but not content.
        _saved.Zip(_expected)
            .Where(pair => !JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(pair.First.StateJson), JsonSerializer.Deserialize<JsonElement>(pair.Second.StateJson)))
            .Select(pair => pair.First.Partition)
            .ShouldBeEmpty();
    }

    Task Destroy() => _connectionString is null ? Task.CompletedTask : dropDatabase(_connectionString);

    NamespaceDbContext CreateContext() => new(SpecDbContextOptions.Kernel<NamespaceDbContext>(_connectionString));

    static KernelFailedPartition Failure(string partition) => new()
    {
        ObserverId = _observerId,
        Partition = partition,
        Attempts = [new() { SequenceNumber = 42, Messages = ["first failure"] }]
    };

    static (Guid Id, string Partition, string ObserverId, bool IsResolved) KeyColumns(FailedPartition row) =>
        (row.Id, row.Partition, row.ObserverId, row.IsResolved);
}
