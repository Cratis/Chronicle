// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserverHandledCountsStorage"/> for MongoDB.
/// </summary>
/// <param name="database">The <see cref="IEventStoreNamespaceDatabase"/> to use for accessing the collection.</param>
public class ObserverHandledCountsStorage(IEventStoreNamespaceDatabase database) : IObserverHandledCountsStorage
{
    readonly IMongoCollection<ObserverPartitionCounts> _collection = database.GetCollection<ObserverPartitionCounts>(WellKnownCollectionNames.ObserverHandledCounts);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>
    /// Gets the observer handled counts indexes.
    /// </summary>
    public static IReadOnlyList<CreateIndexModel<ObserverPartitionCounts>> Indexes { get; } =
    [
        new(
            Builders<ObserverPartitionCounts>.IndexKeys.Ascending(_ => _.Id.ObserverId),
            new CreateIndexOptions { Name = "observer-id" })
    ];

    /// <inheritdoc/>
    public async Task Increment(ObserverId observerId, Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType)
    {
        if (countsPerEventType.Count == 0)
        {
            return;
        }

        await _collection.BulkWriteAsync([CreateIncrement(observerId, partition, countsPerEventType)]).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task Increment(ObserverId observerId, IReadOnlyCollection<KeyValuePair<Key, IReadOnlyDictionary<EventTypeId, EventCount>>> countsPerPartition)
    {
        var entries = countsPerPartition
            .Select((entry, index) => (Entry: entry, Index: index))
            .Where(_ => _.Entry.Value.Count > 0)
            .ToArray();
        var models = entries.Select(_ => CreateIncrement(observerId, _.Entry.Key, _.Entry.Value)).ToArray();
        if (models.Length == 0)
        {
            return;
        }

        try
        {
            await _collection.BulkWriteAsync(models, new BulkWriteOptions { IsOrdered = true }).ConfigureAwait(false);
        }
        catch (MongoBulkWriteException<ObserverPartitionCounts> exception) when (TryGetConfirmedFailureIndex(exception, models, out var failedIndex))
        {
            throw new ObserverHandledCountsPartiallyIncremented(entries[failedIndex].Index, exception);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<EventTypeId, EventCount>> GetFor(ObserverId observerId, Key partition)
    {
        var id = new ObserverPartitionCountsId(observerId, partition.ToString());
        var document = await _collection.Find(_ => _.Id == id).FirstOrDefaultAsync().ConfigureAwait(false);
        if (document is null)
        {
            return ImmutableDictionary<EventTypeId, EventCount>.Empty;
        }

        return document.Counts.ToDictionary(
            _ => (EventTypeId)_.Key,
            _ => (EventCount)_.Value);
    }

    /// <inheritdoc/>
    public async Task SetForRecovery(ObserverId observerId, Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType)
    {
        var id = new ObserverPartitionCountsId(observerId, partition.ToString());
        await _collection.ReplaceOneAsync(
            _ => _.Id == id,
            new ObserverPartitionCounts
        {
            Id = id,
            Counts = countsPerEventType.ToDictionary(_ => _.Key.Value, _ => (long)_.Value.Value)
        },
            new ReplaceOptions { IsUpsert = true }).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveFor(ObserverId observerId, Key partition)
    {
        var id = new ObserverPartitionCountsId(observerId, partition.ToString());
        await _collection.DeleteOneAsync(_ => _.Id == id).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveAllFor(ObserverId observerId)
    {
        await _collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray()).ConfigureAwait(false);
        await _collection.DeleteManyAsync(_ => _.Id.ObserverId == observerId).ConfigureAwait(false);
    }

    static bool TryGetConfirmedFailureIndex(
        MongoBulkWriteException<ObserverPartitionCounts> exception,
        UpdateOneModel<ObserverPartitionCounts>[] models,
        out int failedIndex)
    {
        failedIndex = -1;
        if (exception.WriteConcernError is not null || !exception.Result.IsAcknowledged || exception.WriteErrors.Count != 1)
        {
            return false;
        }

        failedIndex = exception.WriteErrors[0].Index;
        return failedIndex >= 0 &&
            failedIndex < models.Length &&
            exception.Result.ProcessedRequests.SequenceEqual(models.Take(failedIndex + 1), ReferenceEqualityComparer.Instance) &&
            exception.UnprocessedRequests.SequenceEqual(models.Skip(failedIndex + 1), ReferenceEqualityComparer.Instance);
    }

    static UpdateOneModel<ObserverPartitionCounts> CreateIncrement(ObserverId observerId, Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType)
    {
        var id = new ObserverPartitionCountsId(observerId, partition.ToString());
        var increments = countsPerEventType.Select(_ =>
            Builders<ObserverPartitionCounts>.Update.Inc(
                new StringFieldDefinition<ObserverPartitionCounts, long>($"{nameof(ObserverPartitionCounts.Counts)}.{_.Key.Value}"),
                (long)_.Value.Value));
        var update = Builders<ObserverPartitionCounts>.Update.Combine(increments);
        return new UpdateOneModel<ObserverPartitionCounts>(
            Builders<ObserverPartitionCounts>.Filter.Eq(_ => _.Id, id),
            update)
        {
            IsUpsert = true
        };
    }
}
