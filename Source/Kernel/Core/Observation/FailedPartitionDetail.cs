// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The diagnostics for a single failed partition.
/// </summary>
/// <param name="Id">The failed partition identifier.</param>
/// <param name="ObserverId">The observer the partition belongs to.</param>
/// <param name="Partition">The event source the partition is keyed by.</param>
/// <param name="IsResolved">Whether the failure has been resolved.</param>
/// <param name="IsQuarantined">Whether automatic retries are quarantined.</param>
/// <param name="Attempts">The retained attempts made at getting past the failure.</param>
/// <param name="Found">Whether the partition exists in the requested namespace. Other fields are only meaningful when this is true.</param>
[ReadModel]
[BelongsTo(WellKnownServices.FailedPartitionSummaries)]
[StoreCapability("chronicle.event-store.read")]
public record FailedPartitionDetail(
    Guid Id,
    string ObserverId,
    string Partition,
    bool IsResolved,
    bool IsQuarantined,
    IEnumerable<FailedPartitionAttemptDetails> Attempts,
    bool Found = false)
{
    /// <summary>
    /// Reads one failed partition and its retained attempts by identifier.
    /// </summary>
    /// <param name="eventStore">The event store to read from.</param>
    /// <param name="namespace">The namespace to read from.</param>
    /// <param name="id">The failed partition identifier from the summary.</param>
    /// <param name="storage">The storage provider.</param>
    /// <returns>The diagnostics for that partition, with <see cref="Found"/> false when it does not exist.</returns>
    public static async Task<FailedPartitionDetail> GetFailedPartitionDetail(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        Guid id,
        IStorage storage)
    {
        var partition = await storage.GetEventStore(eventStore).GetNamespace(@namespace).FailedPartitions.GetById(new FailedPartitionId(id));
        return partition is null
            ? new(Guid.Empty, string.Empty, string.Empty, false, false, [])
            : new(
                partition.Id.Value,
                partition.ObserverId.Value,
                partition.Partition.ToString(),
                partition.IsResolved,
                partition.IsQuarantined,
                [.. partition.Attempts.Select(FailedPartitionDetailsConverters.ToReadModel)],
                Found: true);
    }
}
