// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions;

/// <summary>
/// Represents an implementation of <see cref="IFailedPartitionsStorage"/> using SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="namespace">The name of the namespace.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class FailedPartitionStorage(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    IDatabase database) : IFailedPartitionsStorage
{
    const int ResolvedIdsPerDelete = 500;

    /// <inheritdoc/>
    public ISubject<IEnumerable<Concepts.Observation.FailedPartition>> ObserveAllFor(ObserverId? observerId = default) =>
        LiveQuery.Observe(
            async () => (await GetFor(observerId)).Partitions.OrderBy(_ => _.Id.Value),
            database,
            "failed-partitions",
            FailedPartitionEqualityComparer.Instance,
            WatchedTables.Of(() => database.Namespace(eventStore, @namespace), context => context.FailedPartitions));

    /// <inheritdoc/>
    public async Task Save(ObserverId observerId, Concepts.Observation.FailedPartitions failedPartitions)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var context = scope.DbContext;
        await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync();

            foreach (var ids in failedPartitions.ResolvedPartitions.Select(partition => partition.Id.Value).Chunk(ResolvedIdsPerDelete))
            {
                await context.FailedPartitions.Where(partition => ids.Contains(partition.Id)).ExecuteDeleteAsync();
            }

            await FailedPartitionUpserts.Write(context, failedPartitions.Partitions.Select(partition => partition.ToEntity()));
            await transaction.CommitAsync();
        });
    }

    /// <inheritdoc/>
    public async Task RemoveAllFor(ObserverId observerId)
    {
        if (observerId is null || string.IsNullOrEmpty(observerId.Value))
        {
            return;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);
        var observerIdValue = observerId.Value;
        var entities = await scope.DbContext.FailedPartitions
            .WhereExact(scope.DbContext, failedPartition => failedPartition.ObserverId, observerIdValue)
            .ToListAsync();
        if (entities.Count == 0)
        {
            return;
        }

        scope.DbContext.FailedPartitions.RemoveRange(entities);
        await scope.DbContext.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public async Task<long> CountUnresolved()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        return await scope.DbContext.FailedPartitions.LongCountAsync(partition => !partition.IsResolved);
    }

    /// <inheritdoc/>
    public async Task<Concepts.Observation.FailedPartitions> GetFor(ObserverId? observerId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var query = scope.DbContext.FailedPartitions.AsQueryable();
        if (observerId is not null)
        {
            var observerIdValue = observerId.Value;
            query = query.WhereExact(scope.DbContext, fp => fp.ObserverId, observerIdValue);
        }

        var entities = await query.ToListAsync();
        var failedPartitions = entities.Select(e => e.ToFailedPartition());

        return new Concepts.Observation.FailedPartitions
        {
            Partitions = failedPartitions
        };
    }

    /// <inheritdoc/>
    public async Task<Concepts.Observation.FailedPartitions> GetFor(IEnumerable<ObserverId> observerIds)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Concepts.Observation.FailedPartitions();
        }
        var idsAsStrings = ids.Select(_ => _.Value).ToArray();

        await using var scope = await database.Namespace(eventStore, @namespace);

        var requested = idsAsStrings.ToHashSet(StringComparer.Ordinal);
        var entities = await scope.DbContext.FailedPartitions
            .Where(fp => idsAsStrings.Contains(fp.ObserverId))
            .ToListAsync();
        var failedPartitions = entities.Where(e => requested.Contains(e.ObserverId)).Select(e => e.ToFailedPartition());

        return new Concepts.Observation.FailedPartitions
        {
            Partitions = failedPartitions
        };
    }

    /// <inheritdoc/>
    public async Task<FailedPartitionSummaryPage> GetSummariesFor(ObserverId? observerId, FailedPartitionId? after, int take)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        await using var scope = await database.Namespace(eventStore, @namespace);
        var context = scope.DbContext;

        var matching = context.FailedPartitions.AsQueryable();
        var page = FailedPartitionSummaryQuery.From(context, after);
        if (observerId is not null)
        {
            matching = matching.WhereExact(context, row => row.ObserverId, observerId.Value);
            page = page.WhereExact(context, row => row.ObserverId, observerId.Value);
        }

        var total = await matching.LongCountAsync();
        var rows = await page.OrderBy(row => row.Id).Take(take).ToArrayAsync();
        return new(rows.Select(row => row.ToSummary()).ToArray(), total);
    }

    /// <inheritdoc/>
    public async Task<Concepts.Observation.FailedPartition?> GetById(FailedPartitionId id)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var row = await scope.DbContext.FailedPartitions.SingleOrDefaultAsync(partition => partition.Id == id.Value);
        return row?.ToFailedPartition();
    }
}
