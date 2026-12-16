// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// A bounded page of failed partition summaries. Pages are live, not a snapshot.
/// </summary>
/// <param name="Items">Matching summaries in identifier order.</param>
/// <param name="TotalCount">The total matching the observer filter, regardless of the cursor.</param>
/// <param name="Next">Continuation identifier if another row was found.</param>
[ReadModel]
[BelongsTo(WellKnownServices.FailedPartitionSummaries)]
[StoreCapability("chronicle.event-store.read")]
public record FailedPartitionListPage(IEnumerable<FailedPartitionListItem> Items, long TotalCount, Guid? Next)
{
    const int MaximumPageSize = 500;

    /// <summary>
    /// Reads failed partition summaries after an exclusive cursor without loading attempt history.
    /// </summary>
    /// <param name="eventStore">The event store to read from.</param>
    /// <param name="namespace">The namespace to read from.</param>
    /// <param name="storage">The storage provider.</param>
    /// <param name="observerId">Optional observer identifier.</param>
    /// <param name="after">The previous page's continuation, or null to start.</param>
    /// <param name="limit">Page size from 1 to 500; zero selects the default of 100.</param>
    /// <returns>A page of summaries, the matching total, and a continuation if more items were found.</returns>
    /// <remarks>
    /// Updates do not move a row. Inserts after the cursor can be returned on later pages, but inserts before it
    /// require restarting at the beginning. The page and total may reflect different instants under concurrent writes.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The limit is negative or exceeds 500.</exception>
    public static async Task<FailedPartitionListPage> GetFailedPartitionSummaries(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IStorage storage,
        string? observerId = null,
        Guid? after = null,
        int limit = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumPageSize);
        var take = limit == 0 ? 100 : limit;
        var page = await storage.GetEventStore(eventStore).GetNamespace(@namespace).FailedPartitions.GetSummariesFor(
            string.IsNullOrEmpty(observerId) ? null : new ObserverId(observerId),
            after is { } id ? new FailedPartitionId(id) : null,
            take + 1);
        Guid? next = page.Items.Count > take ? page.Items[take - 1].Id.Value : null;
        var items = page.Items.Take(take).Select(row => new FailedPartitionListItem(
            row.Id.Value, row.ObserverId.Value, row.Partition.ToString(), row.IsResolved, row.IsQuarantined, row.AttemptCount)
        {
            LastAttemptAt = row.LastAttemptAt,
            LastErrorGlimpse = row.LastErrorGlimpse
        }).ToArray();
        return new(items, page.TotalCount, next);
    }
}
