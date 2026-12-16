// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation;

/// <summary>
/// Represents an in-memory implementation of <see cref="IFailedPartitionsStorage"/>.
/// </summary>
public sealed class FailedPartitionStorage : IFailedPartitionsStorage, IDisposable
{
    readonly ConcurrentDictionary<FailedPartitionId, FailedPartition> _partitions = new();
    readonly ReplaySubject<IEnumerable<FailedPartition>> _allSubject = new(1);

    /// <summary>
    /// Initializes a new instance of the <see cref="FailedPartitionStorage"/> class.
    /// </summary>
    public FailedPartitionStorage() => _allSubject.OnNext(Snapshot());

    /// <inheritdoc/>
    public ISubject<IEnumerable<FailedPartition>> ObserveAllFor(ObserverId? observerId = default)
    {
        if (observerId is null)
        {
            return _allSubject;
        }

        var filtered = new ReplaySubject<IEnumerable<FailedPartition>>(1);
        filtered.OnNext(SnapshotFor(observerId));
        _allSubject.Subscribe(_ => filtered.OnNext(SnapshotFor(observerId)));
        return filtered;
    }

    /// <inheritdoc/>
    public Task Save(ObserverId observerId, FailedPartitions failedPartitions)
    {
        foreach (var resolved in failedPartitions.ResolvedPartitions)
        {
            _partitions.TryRemove(resolved.Id, out _);
        }

        foreach (var partition in failedPartitions.Partitions)
        {
            _partitions[partition.Id] = partition;
        }

        _allSubject.OnNext(Snapshot());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAllFor(ObserverId observerId)
    {
        var removedAny = false;
        foreach (var partition in SnapshotFor(observerId))
        {
            removedAny |= _partitions.TryRemove(partition.Id, out _);
        }

        if (removedAny)
        {
            _allSubject.OnNext(Snapshot());
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<long> CountUnresolved() => Task.FromResult(_partitions.LongCount(entry => !entry.Value.IsResolved));

    /// <inheritdoc/>
    public Task<FailedPartitions> GetFor(ObserverId? observerId)
    {
        var partitions = observerId is null
            ? Snapshot()
            : SnapshotFor(observerId);

        return Task.FromResult(new FailedPartitions { Partitions = partitions });
    }

    /// <inheritdoc/>
    public Task<FailedPartitions> GetFor(IEnumerable<ObserverId> observerIds)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Task.FromResult(new FailedPartitions());
        }

        var partitions = _partitions.Values.Where(_ => ids.Contains(_.ObserverId)).ToArray();
        return Task.FromResult(new FailedPartitions { Partitions = partitions });
    }

    /// <inheritdoc/>
    public Task<FailedPartitionSummaryPage> GetSummariesFor(ObserverId? observerId, FailedPartitionId? after, int take)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // Keep only the smallest 'take' matching identifiers beyond the cursor while counting all matches.
        var page = new PriorityQueue<FailedPartition, Guid>(Comparer<Guid>.Create((left, right) => right.CompareTo(left)));
        var total = 0L;
        foreach (var partition in FindSummaryMatches(observerId))
        {
            total++;
            var id = partition.Id.Value;
            if (after is not null && id.CompareTo(after.Value) <= 0) continue;
            page.Enqueue(partition, id);
            if (page.Count > take) page.Dequeue();
        }

        return Task.FromResult(new FailedPartitionSummaryPage(ReadSummariesInAscendingOrder(page), total));
    }

    /// <inheritdoc/>
    public Task<FailedPartition?> GetById(FailedPartitionId id) => Task.FromResult(_partitions.GetValueOrDefault(id));

    /// <inheritdoc/>
    public void Dispose() => _allSubject.Dispose();

    static FailedPartitionSummary[] ReadSummariesInAscendingOrder(PriorityQueue<FailedPartition, Guid> page)
    {
        var items = new FailedPartitionSummary[page.Count];
        for (var index = items.Length - 1; index >= 0; index--)
        {
            var partition = page.Dequeue();
            var attemptCount = partition.Attempts.Count();
            var lastAttempt = attemptCount == 0 ? null : partition.LastAttempt;
            items[index] = new(partition.Id, partition.ObserverId, partition.Partition, partition.IsResolved, partition.IsQuarantined, attemptCount)
            {
                LastAttemptAt = lastAttempt?.Occurred,
                LastFailureKind = lastAttempt?.Kind ?? FailureKind.Unknown
            };
        }

        return items;
    }

    IEnumerable<FailedPartition> FindSummaryMatches(ObserverId? observerId) =>
        _partitions.Select(entry => entry.Value).Where(partition => observerId is null || partition.ObserverId == observerId);

    FailedPartition[] Snapshot() => _partitions.Values.ToArray();

    FailedPartition[] SnapshotFor(ObserverId observerId) =>
        _partitions.Values.Where(_ => _.ObserverId == observerId).ToArray();
}
