// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Represents an implementation of <see cref="IFailedPartitionsStorage"/> for MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ObserverStateStorage"/> class.
/// </remarks>
/// <param name="database">Provider for <see cref="IEventStoreNamespaceDatabase"/>.</param>
public class FailedPartitionStorage(IEventStoreNamespaceDatabase database) : IFailedPartitionsStorage
{
    readonly IMongoCollection<FailedPartition> _collection = database.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>
    /// Gets the failed partition indexes.
    /// </summary>
    internal static IReadOnlyList<CreateIndexModel<FailedPartition>> Indexes { get; } =
    [
        new(Builders<FailedPartition>.IndexKeys.Ascending(_ => _.ObserverId), new CreateIndexOptions { Name = "observerId", Background = true })
    ];

    /// <inheritdoc/>
    public ISubject<IEnumerable<FailedPartition>> ObserveAllFor(ObserverId? observerId = default)
    {
        if (observerId == default) return _collection.Observe();
        return _collection.Observe(_ => _.ObserverId == observerId);
    }

    /// <inheritdoc/>
    public async Task Save(ObserverId observerId, FailedPartitions failedPartitions)
    {
        await EnsureIndexes().ConfigureAwait(false);

        // One request for everything, instead of a round trip per partition.
        var writes = new List<WriteModel<FailedPartition>>();
        foreach (var failedPartition in failedPartitions.ResolvedPartitions)
        {
            writes.Add(new DeleteOneModel<FailedPartition>(Builders<FailedPartition>.Filter.Eq(_ => _.Id, failedPartition.Id)));
        }

        foreach (var failedPartition in failedPartitions.Partitions)
        {
            writes.Add(new ReplaceOneModel<FailedPartition>(Builders<FailedPartition>.Filter.Eq(_ => _.Id, failedPartition.Id), failedPartition) { IsUpsert = true });
        }

        if (writes.Count > 0)
        {
            await _collection.BulkWriteAsync(writes, new BulkWriteOptions { IsOrdered = false }).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task RemoveAllFor(ObserverId observerId)
    {
        await EnsureIndexes().ConfigureAwait(false);
        await _collection.DeleteManyAsync(_ => _.ObserverId == observerId).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<long> CountUnresolved() =>
        // A missing IsResolved field has the same meaning as false on older documents.
        _collection.CountDocumentsAsync(Builders<FailedPartition>.Filter.Ne(partition => partition.IsResolved, true));

    /// <inheritdoc/>
    public async Task<FailedPartitions> GetFor(ObserverId? observerId)
    {
        await EnsureIndexes().ConfigureAwait(false);
        using var cursor = observerId is null
            ? await _collection.FindAsync(_ => true).ConfigureAwait(false)
            : await _collection.FindAsync(_ => _.ObserverId == observerId).ConfigureAwait(false);

        return new FailedPartitions
        {
            Partitions = await cursor.ToListAsync()
        };
    }

    /// <inheritdoc/>
    public async Task<FailedPartitions> GetFor(IEnumerable<ObserverId> observerIds)
    {
        await EnsureIndexes().ConfigureAwait(false);
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new FailedPartitions();
        }

        using var cursor = await _collection.FindAsync(_ => ids.Contains(_.ObserverId)).ConfigureAwait(false);

        return new FailedPartitions
        {
            Partitions = await cursor.ToListAsync()
        };
    }

    /// <inheritdoc/>
    public async Task<FailedPartitionSummaryPage> GetSummariesFor(ObserverId? observerId, FailedPartitionId? after, int take)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        await EnsureIndexes().ConfigureAwait(false);

        var filters = Builders<FailedPartition>.Filter;
        var matching = observerId is null ? filters.Empty : filters.Eq(partition => partition.ObserverId, observerId);
        var total = await _collection.CountDocumentsAsync(matching).ConfigureAwait(false);
        var page = after is null ? matching : matching & filters.Gt(partition => partition.Id, after);

        var rows = await _collection.Aggregate()
            .Match(page)
            .SortBy(partition => partition.Id)
            .Limit(take)
            .Project(partition => new
            {
                partition.Id,
                partition.ObserverId,
                partition.Partition,
                IsResolved = (bool?)partition.IsResolved ?? false,
                IsQuarantined = (bool?)partition.IsQuarantined ?? false,
                AttemptCount = (partition.Attempts ?? Array.Empty<FailedPartitionAttempt>()).Count(),
                LastAttempt = (partition.Attempts ?? Array.Empty<FailedPartitionAttempt>()).LastOrDefault()
            })
            .Project(row => new
            {
                row.Id,
                row.ObserverId,
                row.Partition,
                row.IsResolved,
                row.IsQuarantined,
                row.AttemptCount,
                LastAttemptAt = (DateTimeOffset?)row.LastAttempt!.Occurred,
                LastFailureKind = (FailureKind?)row.LastAttempt!.Kind ?? FailureKind.Unknown
            })
            .ToListAsync().ConfigureAwait(false);

        var summaries = rows.Select(row => new FailedPartitionSummary(row.Id, row.ObserverId, row.Partition, row.IsResolved, row.IsQuarantined, row.AttemptCount)
        {
            LastAttemptAt = row.LastAttemptAt,
            LastFailureKind = row.LastFailureKind
        }).ToArray();
        return new(summaries, total);
    }

    /// <inheritdoc/>
    public async Task<FailedPartition?> GetById(FailedPartitionId id) =>
        await _collection.Find(partition => partition.Id == id).FirstOrDefaultAsync().ConfigureAwait(false);

    Task EnsureIndexes() => _collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());
}
