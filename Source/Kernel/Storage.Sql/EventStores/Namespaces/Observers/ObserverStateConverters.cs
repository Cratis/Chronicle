// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers;

/// <summary>
/// Converter methods for working with <see cref="Observation.ObserverState"/> converting to and from SQL representations.
/// </summary>
public static class ObserverStateConverters
{
    /// <summary>
    /// Convert to a <see cref="ObserverState">SQL</see> representation.
    /// </summary>
    /// <param name="definition"><see cref="Concepts.Observation.Reactors.ReactorDefinition"/> to convert.</param>
    /// <returns>Converted <see cref="ObserverState"/>.</returns>
    public static ObserverState ToSql(this Observation.ObserverState definition) =>
        new()
        {
            Id = definition.Identifier,
            Owner = definition.Owner?.Value,
            PartitionClaims = definition.PartitionClaims is null ? null : JsonSerializer.Serialize(definition.PartitionClaims, ObserverStateJson.Options),
            ObserverWideClaim = definition.ObserverWideClaim is null ? null : JsonSerializer.Serialize(definition.ObserverWideClaim, ObserverStateJson.Options),
            OwnershipRevision = definition.OwnershipRevision?.Value,
            TypeSetControl = ObserverTypeSetControlJson.Serialize(definition.TypeSetControl),
            DeliveryFences = definition.DeliveryFences is null ? null : JsonSerializer.Serialize(definition.DeliveryFences, ObserverStateJson.Options),
            Initialization = definition.Initialization is null ? null : JsonSerializer.Serialize(definition.Initialization, ObserverStateJson.Options),
            AlertLifecycleId = definition.AlertLifecycleId,
            AlertRevision = definition.AlertRevision,
            AlertDisposition = definition.AlertDisposition,
            QuarantineEpisodeId = definition.QuarantineEpisodeId,
            QuarantineReason = definition.QuarantineReason,
            QuarantineReasonEpisodeId = definition.QuarantineReasonEpisodeId,
            WebhookProbe = definition.WebhookProbe is null ? null : JsonSerializer.Serialize(definition.WebhookProbe, ObserverStateJson.Options),
            WebhookRetirement = definition.WebhookRetirement is null ? null : JsonSerializer.Serialize(definition.WebhookRetirement, ObserverStateJson.Options),
            DurableSubscription = definition.DurableSubscription is null ? null : JsonSerializer.Serialize(definition.DurableSubscription, ObserverStateJson.Options),
            LastHandledEventSequenceNumber = definition.LastHandledEventSequenceNumber,
            NextEventSequenceNumber = definition.NextEventSequenceNumber,
            TailEventSequenceNumber = definition.TailEventSequenceNumber,
            RunningState = definition.RunningState,
            ReplayingPartitions = definition.ReplayingPartitions.Select(partition => partition.Value.ToString()!).ToHashSet(),
            CatchingUpPartitions = definition.CatchingUpPartitions.Select(partition => partition.Value.ToString()!).ToHashSet(),
            InFlightPartitions = definition.InFlightPartitions.Count == 0
                ? null
                : JsonSerializer.Serialize(
                    definition.InFlightPartitions.Select(p => p.Value.ToString()!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
                    ObserverStateJson.Options),
            HeldBackDeliveries = definition.HeldBackDeliveries?.Any() != true
                ? null
                : JsonSerializer.Serialize(definition.HeldBackDeliveries.ToArray(), ObserverStateJson.Options),
            PartitionRepairs = definition.PartitionRepairs is { Length: > 0 }
                ? JsonSerializer.Serialize(definition.PartitionRepairs, ObserverStateJson.Options)
                : null,
            FailedPartitions = [], // The table is authoritative (#6441); the column stays, written empty, for older kernels.
            FailedPartitionCount = definition.FailedPartitionCount,
            IsReplaying = definition.IsReplaying,
            SubscribesToAllEvents = definition.SubscribesToAllEvents,
            HandledEventCount = definition.HandledEventCount.Value,
            HandledEventCountPerEventType = definition.HandledEventCountPerEventType.ToDictionary(kvp => kvp.Key.Value, kvp => kvp.Value.Value)
        };

    /// <summary>
    /// Convert to <see cref="Observation.ObserverState"/> from <see cref="ObserverState"/>.
    /// </summary>
    /// <param name="state"><see cref="ObserverState"/> to convert from.</param>
    /// <returns>Converted <see cref="Observation.ObserverState"/>.</returns>
    public static Observation.ObserverState ToKernel(this ObserverState state) =>
        new(
            state.Id,
            state.LastHandledEventSequenceNumber,
            state.RunningState,
            state.ReplayingPartitions.Select(partition => (Key)partition).ToHashSet(),
            state.CatchingUpPartitions.Select(partition => (Key)partition).ToHashSet(),
            [], // The legacy FailedPartitions column is ignored; the table is authoritative (#6441).
            state.FailedPartitionCount,
            state.IsReplaying,
            state.SubscribesToAllEvents)
        {
            Owner = state.Owner is null ? null : new Concepts.EventSequences.EventSequenceId(state.Owner),
            PartitionClaims = state.PartitionClaims is null ? null : JsonSerializer.Deserialize<Observation.PartitionClaim[]>(state.PartitionClaims, ObserverStateJson.Options),
            ObserverWideClaim = state.ObserverWideClaim is null ? null : JsonSerializer.Deserialize<Observation.ObserverWideClaim>(state.ObserverWideClaim, ObserverStateJson.Options),
            OwnershipRevision = state.OwnershipRevision is null ? null : new Observation.OwnershipRevision(state.OwnershipRevision.Value),
            TypeSetControl = ObserverTypeSetControlJson.Deserialize(state.TypeSetControl),
            DeliveryFences = state.DeliveryFences is null ? null : JsonSerializer.Deserialize<Observation.DeliveryFenceState[]>(state.DeliveryFences, ObserverStateJson.Options),
            InFlightPartitions = state.InFlightPartitions is null
                ? new HashSet<Key>()
                : JsonSerializer.Deserialize<string[]>(state.InFlightPartitions, ObserverStateJson.Options)!.Select(p => (Key)p).ToHashSet(),
            HeldBackDeliveries = state.HeldBackDeliveries is null ? null : JsonSerializer.Deserialize<Observation.HeldBackPartition[]>(state.HeldBackDeliveries, ObserverStateJson.Options),
            PartitionRepairs = state.PartitionRepairs is null ? null : JsonSerializer.Deserialize<Observation.PartitionRepairState[]>(state.PartitionRepairs, ObserverStateJson.Options),
            Initialization = state.Initialization is null ? null : JsonSerializer.Deserialize<Observation.ObserverInitialization>(state.Initialization, ObserverStateJson.Options),
            AlertLifecycleId = state.AlertLifecycleId,
            AlertRevision = state.AlertRevision,
            AlertDisposition = state.AlertDisposition,
            QuarantineEpisodeId = state.QuarantineEpisodeId,
            QuarantineReason = state.QuarantineReason.GetValueOrDefault(),
            QuarantineReasonEpisodeId = state.QuarantineReasonEpisodeId,
            WebhookProbe = state.WebhookProbe is null ? null : JsonSerializer.Deserialize<Observation.WebhookProbeState>(state.WebhookProbe, ObserverStateJson.Options),
            WebhookRetirement = state.WebhookRetirement is null ? null : JsonSerializer.Deserialize<Observation.WebhookRetirement>(state.WebhookRetirement, ObserverStateJson.Options),
            DurableSubscription = state.DurableSubscription is null ? null : JsonSerializer.Deserialize<Observation.ObserverDurableSubscription>(state.DurableSubscription, ObserverStateJson.Options),
            NextEventSequenceNumber = state.NextEventSequenceNumber,
            TailEventSequenceNumber = state.TailEventSequenceNumber,
            HandledEventCount = state.HandledEventCount,
            HandledEventCountPerEventType = state.HandledEventCountPerEventType?.ToDictionary(kvp => (Concepts.Events.EventTypeId)kvp.Key, kvp => (Concepts.Events.EventCount)kvp.Value) ?? new Dictionary<Concepts.Events.EventTypeId, Concepts.Events.EventCount>()
        };
}
