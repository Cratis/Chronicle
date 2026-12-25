// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using Cratis.Arc.EntityFrameworkCore.Json;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers;

/// <summary>
/// Represents an event type.
/// </summary>
public class ObserverState
{
    /// <summary>
    /// Gets or sets the unique identifier for the observer.
    /// </summary>
    [Key]
    public required ObserverId Id { get; set; }

    /// <summary>
    /// Gets or sets the owning event sequence, or null for legacy, unowned state.
    /// </summary>
    [ConcurrencyCheck]
    public string? Owner { get; set; }

    /// <summary>
    /// Gets or sets the opaque revision of this snapshot, absent on legacy rows.
    /// </summary>
    [ConcurrencyCheck]
    public Guid? Revision { get; set; }

    /// <summary>
    /// Gets or sets the serialized shadow partition claims, absent on legacy rows.
    /// </summary>
    public string? PartitionClaims { get; set; }

    /// <summary>
    /// Gets or sets the serialized shadow observer-wide claim, absent on legacy rows.
    /// </summary>
    public string? ObserverWideClaim { get; set; }

    /// <summary>
    /// Gets or sets the shadow ownership revision, absent on legacy rows.
    /// </summary>
    public ulong? OwnershipRevision { get; set; }

    /// <summary>
    /// Gets or sets when the running state last changed, absent on legacy rows.
    /// </summary>
    /// <remarks>
    /// Deliberately not mapped by the state converters and preserved by state saves.
    /// </remarks>
    public DateTimeOffset? RunningStateChangedAt { get; set; }

    /// <summary>
    /// Gets or sets when a client was last seen holding a subscription to the observer, absent until first recorded.
    /// </summary>
    /// <remarks>
    /// Deliberately not mapped by the state converters and preserved by state saves.
    /// </remarks>
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>
    /// Gets or sets the serialized type-set control, or null before initialization.
    /// </summary>
    [ConcurrencyCheck]
    public string? TypeSetControl { get; set; }

    /// <summary>
    /// Gets or sets serialized observer initialization and latest refusal reasons, absent on legacy rows.
    /// </summary>
    public string? Initialization { get; set; }

    /// <summary>
    /// Gets or sets the outstanding delivery fence snapshot, absent on legacy state.
    /// </summary>
    public string? DeliveryFences { get; set; }

    /// <summary>
    /// Gets or sets the JSON array of partitions with a batch handed to the subscriber but not yet acknowledged, or null when there are none.
    /// Null for rows written before the column existed.
    /// </summary>
    public string? InFlightPartitions { get; set; }

    /// <summary>
    /// Gets or sets the JSON array of live deliveries held back for catching-up partitions, or null when there are none.
    /// Null for rows written before the column existed.
    /// </summary>
    public string? HeldBackDeliveries { get; set; }

    /// <summary>
    /// Gets or sets the JSON array of requested partition replays that have not run yet, or null when there are none.
    /// Null for rows written before the column existed.
    /// </summary>
    public string? PartitionRepairs { get; set; }

    /// <summary>
    /// Gets or sets the source-owned alert lifecycle token.
    /// </summary>
    public Guid AlertLifecycleId { get; set; }

    /// <summary>
    /// Gets or sets the committed alert revision.
    /// </summary>
    public long AlertRevision { get; set; }

    /// <summary>
    /// Gets or sets the alert lifecycle disposition.
    /// </summary>
    public AlertDisposition AlertDisposition { get; set; }

    /// <summary>
    /// Gets or sets the current quarantine episode identity.
    /// </summary>
    public Guid? QuarantineEpisodeId { get; set; }

    /// <summary>
    /// Gets or sets the recorded reason for the observer's quarantine, or null for legacy rows.
    /// </summary>
    public ObserverQuarantineReason? QuarantineReason { get; set; }

    /// <summary>
    /// Gets or sets the quarantine episode for which the reason was recorded.
    /// </summary>
    public Guid? QuarantineReasonEpisodeId { get; set; }

    /// <summary>Gets or sets serialized optional webhook probe coordination.</summary>
    public string? WebhookProbe { get; set; }

    /// <summary>
    /// Gets or sets the retained webhook fault JSON.
    /// </summary>
    public string? WebhookRetirement { get; set; }

    /// <summary>Gets or sets the serialized optional durable subscription of the observer (decision 0034).</summary>
    public string? DurableSubscription { get; set; }

    /// <summary>
    /// Gets or sets the sequence number of the last event the observer handled.
    /// </summary>
    public ulong LastHandledEventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the sequence number of the next event the observer is expecting to handle.
    /// </summary>
    /// <remarks>
    /// Persisting this is essential: when the grain reactivates and reloads its state, the
    /// state machine reads NextEventSequenceNumber to decide whether catch-up is needed.
    /// Without it the observer cannot know how far it has progressed and will re-deliver
    /// already-handled events to subscribers on every reactivation, producing duplicate
    /// reactor invocations.
    /// </remarks>
    public ulong NextEventSequenceNumber { get; set; }

    /// <summary>
    /// Gets or sets the tail sequence number for the observer.
    /// </summary>
    public ulong TailEventSequenceNumber { get; set; } = ulong.MaxValue;

    /// <summary>
    /// Gets or sets the running state of the observer.
    /// </summary>
    public ObserverRunningState RunningState { get; set; } = ObserverRunningState.Unknown;

    /// <summary>
    /// Gets or sets the individual partitions that are currently being replayed.
    /// </summary>
    [Json]
    public ISet<string> ReplayingPartitions { get; set; } = new HashSet<string>();

    /// <summary>
    /// Gets or sets the individual partitions that are catching up.
    /// </summary>
    [Json]
    public ISet<string> CatchingUpPartitions { get; set; } = new HashSet<string>();

    /// <summary>
    /// Gets or sets the legacy collection of <see cref="FailedPartition"/> copies. Always written empty and never read:
    /// the FailedPartitions table is authoritative. Kept so older kernels in a rolling upgrade can still read the row.
    /// </summary>
    [Json]
    public IEnumerable<FailedPartition> FailedPartitions { get; set; } = [];

    /// <summary>
    /// Gets or sets the count of failed partitions for the observer.
    /// </summary>
    public int FailedPartitionCount { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the observer is currently replaying events.
    /// </summary>
    public bool IsReplaying { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the observer subscribes to all event types.
    /// </summary>
    public bool SubscribesToAllEvents { get; set; }

    /// <summary>
    /// Gets or sets the number of events handled by the observer.
    /// </summary>
    public ulong HandledEventCount { get; set; }

    /// <summary>
    /// Gets or sets the number of events handled per event type, or null for legacy rows.
    /// </summary>
    [Json]
    public IDictionary<string, ulong>? HandledEventCountPerEventType { get; set; } = new Dictionary<string, ulong>();
}
