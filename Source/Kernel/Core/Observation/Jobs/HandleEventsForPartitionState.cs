// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents the state for a <see cref="IHandleEventsForPartition"/> job step.
/// </summary>
public class HandleEventsForPartitionState : JobStepState
{
    /// <summary>
    /// Gets or sets the failure episode that owns the recovery.
    /// </summary>
    public FailedPartitionId? EpisodeId { get; set; }

    /// <summary>Gets or sets whether this step retries a failed partition, or null for older steps.</summary>
    public bool? RetriesFailedPartition { get; set; }

    /// <summary>Gets or sets whether the first read of the retry's position has been persisted.</summary>
    public bool RetryPositionCaptured { get; set; }

    /// <summary>Gets or sets the destination whose position was read, or null for an unknown result.</summary>
    public string? RetryPositionDestination { get; set; }

    /// <summary>Gets or sets the last handled event before delivery, or null for absence or an unknown result.</summary>
    public EventSequenceNumber? RetryPosition { get; set; }

    /// <summary>
    /// Gets or sets the deferral that owns the recovery.
    /// </summary>
    public Guid? DeferralId { get; set; }

    /// <summary>
    /// Gets or sets the replay operation that scheduled the step, or null when it was not scheduled by a replay.
    /// </summary>
    public ReplayEpoch? ReplayEpoch { get; set; }

    /// <summary>
    /// The <see cref="ObserverKey"/> for the observer.
    /// </summary>
    public ObserverKey ObserverKey { get; set; } = ObserverKey.NotSet;

    /// <summary>
    /// Gets or sets the <see cref="Key"/> partition that the events should be processed for.
    /// </summary>
    public Key Partition { get; set; } = Key.Undefined;

    /// <summary>
    /// Gets or sets the last successfully handled event sequence number.
    /// </summary>
    public EventSequenceNumber LastSuccessfullyHandledEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the <see cref="EventSequenceNumber"/> to start processing from.
    /// </summary>
    public EventSequenceNumber StartEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the <see cref="EventSequenceNumber"/> to stop processing at.
    /// </summary>
    public EventSequenceNumber EndEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the <see cref="EventObservationState"/>.
    /// </summary>
    public EventObservationState EventObservationState { get; set; } = EventObservationState.None;

    /// <summary>
    /// Gets or sets the identity of the replay job that prepared the step, absent for legacy steps.
    /// </summary>
    public JobId? ReplayJobId { get; set; }

    /// <summary>
    /// Gets or sets the collection of <see cref="EventType"/> to process.
    /// </summary>
    public IEnumerable<EventType> EventTypes { get; set; } = [];

    /// <summary>
    /// Gets or sets the <see cref="ObserverReaderScope"/> the step reads with. Null for a step persisted before steps carried a scope.
    /// </summary>
    public ObserverReaderScope? ReaderScope { get; set; }

    /// <summary>Gets or sets the token for the retry start this run covers.</summary>
    public Guid? RecoveryToken { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the step may rebuild the read model of the partition from its first event.
    /// </summary>
    public bool RebuildsReadModel { get; set; }

    /// <summary>
    /// Gets or sets the ownership epoch the job was started with, absent for legacy steps.
    /// </summary>
    public ulong? OwnershipEpoch { get; set; }
}
