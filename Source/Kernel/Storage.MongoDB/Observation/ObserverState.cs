// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson.Serialization.Attributes;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;
#pragma warning disable CA1849, MA0042 // MongoDB breaks the Orleans task model internally, so it won't return to the task scheduler

/// <summary>
/// Represents the state of an observer.
/// </summary>
public class ObserverState
{
    /// <summary>
    /// Gets or sets the unique identifier of the observer.
    /// </summary>
    public ObserverId Id { get; set; } = ObserverId.Unspecified;

    /// <summary>
    /// Gets or sets the owning event sequence, absent on legacy state.
    /// </summary>
    [BsonIgnoreIfNull]
    public EventSequenceId? Owner { get; set; }

    /// <summary>
    /// Gets or sets the opaque revision of this snapshot, absent on legacy records.
    /// </summary>
    [BsonIgnoreIfNull]
    [BsonGuidRepresentation(global::MongoDB.Bson.GuidRepresentation.Standard)]
    public Guid? Revision { get; set; }

    /// <summary>
    /// Gets or sets the shadow partition claims, absent on legacy state.
    /// </summary>
    [BsonIgnoreIfNull]
    public IEnumerable<PartitionClaim>? PartitionClaims { get; set; }

    /// <summary>
    /// Gets or sets the shadow observer-wide claim, absent on legacy state.
    /// </summary>
    [BsonIgnoreIfNull]
    public ObserverWideClaim? ObserverWideClaim { get; set; }

    /// <summary>
    /// Gets or sets the shadow ownership revision, absent on legacy state.
    /// </summary>
    [BsonIgnoreIfNull]
    public OwnershipRevision? OwnershipRevision { get; set; }

    /// <summary>
    /// Gets or sets the type-set control, absent before initialization.
    /// </summary>
    [BsonElement("typeSetControl")]
    [BsonIgnoreIfNull]
    public ObserverTypeSetControl? TypeSetControl { get; set; }

    /// <summary>
    /// Gets or sets the initialization state, absent before initialization.
    /// </summary>
    [BsonElement("initialization")]
    [BsonIgnoreIfNull]
    public ObserverInitialization? Initialization { get; set; }

    /// <summary>
    /// Gets or sets the outstanding delivery fence snapshot, absent on legacy state.
    /// </summary>
    [BsonIgnoreIfNull]
    public IEnumerable<DeliveryFenceState>? DeliveryFences { get; set; }

    /// <summary>
    /// Gets or sets the live deliveries held back for catching-up partitions, or null for none and for older documents.
    /// </summary>
    public IEnumerable<HeldBackPartition>? HeldBackDeliveries { get; set; }

    /// <summary>
    /// Gets or sets the requested partition replays that have not run yet, or null for none and for older documents.
    /// </summary>
    [BsonIgnoreIfNull]
#pragma warning disable CA1819 // The array is the persisted shape of the requests
    public PartitionRepairState[]? PartitionRepairs { get; set; }
#pragma warning restore CA1819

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
    /// Gets or sets the recorded reason for the observer's quarantine.
    /// </summary>
    public ObserverQuarantineReason QuarantineReason { get; set; }

    /// <summary>
    /// Gets or sets the quarantine episode for which the reason was recorded.
    /// </summary>
    public Guid? QuarantineReasonEpisodeId { get; set; }

    /// <summary>Gets or sets the optional durable webhook probe control.</summary>
    [BsonIgnoreIfNull]
    public WebhookProbeState? WebhookProbe { get; set; }

    /// <summary>
    /// Gets or sets the retained webhook fault.
    /// </summary>
    public WebhookRetirement? WebhookRetirement { get; set; }

    /// <summary>Gets or sets the optional durable subscription of the observer (decision 0034).</summary>
    [BsonElement("durableSubscription")]
    [BsonIgnoreIfNull]
    public ObserverDurableSubscription? DurableSubscription { get; set; }

    /// <summary>
    /// Gets or sets when the running state last changed, absent on legacy state.
    /// </summary>
    /// <remarks>
    /// Deliberately not mapped by the state converters and not part of the Save update, so progress saves preserve it.
    /// </remarks>
    [BsonElement("runningStateChangedAt")]
    [BsonIgnoreIfNull]
    public DateTimeOffset? RunningStateChangedAt { get; set; }

    /// <summary>
    /// Gets or sets when a client was last seen holding a subscription to the observer, absent until first recorded.
    /// </summary>
    /// <remarks>
    /// Deliberately not mapped by the state converters and not part of the Save update, so progress saves preserve it.
    /// </remarks>
    [BsonElement("lastSeenAt")]
    [BsonIgnoreIfNull]
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>
    /// Gets or sets the last handled event sequence number.
    /// </summary>
    public EventSequenceNumber LastHandledEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the next event sequence number.
    /// </summary>
    public EventSequenceNumber NextEventSequenceNumber { get; set; } = EventSequenceNumber.First;

    /// <summary>
    /// Gets or sets the current tail event sequence number.
    /// </summary>
    public EventSequenceNumber TailEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the current running state of the observer.
    /// </summary>
    public ObserverRunningState RunningState { get; set; } = ObserverRunningState.Unknown;

    /// <summary>
    /// Gets or sets the set of partitions being replayed.
    /// </summary>
    public IEnumerable<Key> ReplayingPartitions { get; set; } = [];

    /// <summary>
    /// Gets or sets the set of partitions being caught up.
    /// </summary>
    public IEnumerable<Key> CatchingUpPartitions { get; set; } = [];

    /// <summary>
    /// Gets or sets the partitions that have an in-flight (started but not yet acknowledged) event batch.
    /// </summary>
    public IEnumerable<Key> InFlightPartitions { get; set; } = [];

    /// <summary>
    /// Gets or sets the count of failed partitions for the observer.
    /// </summary>
    public int FailedPartitionCount { get; set; }

    /// <summary>
    /// Gets a value indicating whether the observer is currently replaying events.
    /// </summary>
    public bool IsReplaying { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the observer subscribes to all event types.
    /// </summary>
    public bool SubscribesToAllEvents { get; set; }

    /// <summary>
    /// Gets or sets the total number of events the observer has successfully handled.
    /// </summary>
    public ulong HandledEventCount { get; set; }

    /// <summary>
    /// Gets or sets the number of events successfully handled, broken down by event type identifier.
    /// </summary>
    public IDictionary<string, ulong> HandledEventCountPerEventType { get; set; } = new Dictionary<string, ulong>();

    /// <summary>
    /// Gets or sets the legacy per-partition handled-event counts, broken down by event type identifier.
    /// </summary>
    /// <remarks>
    /// Retained only so that documents written before the per-partition counts were moved to their own
    /// collection can still be read and split into that collection on first load. New state is never written
    /// with this field populated; it is cleared once migrated.
    /// </remarks>
    public IDictionary<string, IDictionary<string, ulong>> HandledEventCountPerPartition { get; set; } = new Dictionary<string, IDictionary<string, ulong>>();
}
