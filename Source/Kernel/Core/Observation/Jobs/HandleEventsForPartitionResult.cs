// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents the result of handling events for a partition.
/// </summary>
/// <param name="LastHandledEventSequenceNumber">The sequence number of the last successfully handled event.</param>
public record HandleEventsForPartitionResult(EventSequenceNumber LastHandledEventSequenceNumber)
{
    /// <summary>
    /// Gets the durable deferral when this step stopped without completing delivery.
    /// </summary>
    public PartitionDeferral? Deferral { get; init; }

    /// <summary>
    /// Gets the sequence number of the last event the step read and dealt with, whether it handed it to the
    /// subscriber or left it out because the observer's filters exclude it.
    /// </summary>
    /// <remarks>
    /// Only set by a step that completed. Events excluded by the observer's filters are never handled, so the
    /// last handled event alone cannot say how far the step got - this is what lets the observer move past them
    /// without claiming they were handled.
    /// </remarks>
    public EventSequenceNumber LastScannedEventSequenceNumber { get; init; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets whether the step read its range without resuming from a checkpoint and every delivery was acknowledged.
    /// </summary>
    public bool AllReadEventsAcknowledged { get; init; }

    /// <summary>
    /// Gets whether the step rebuilt the partition's read model from its first event and replaced the stored one, or
    /// removed it when no event was left. A step from an older version never sets it.
    /// </summary>
    public bool ReadModelReplaced { get; init; }

    /// <summary>
    /// Gets the event types the step read.
    /// </summary>
    public IEnumerable<EventType> EventTypesRead { get; init; } = [];

    /// <summary>
    /// Gets the observer filters the step applied to the events it read. A step without filters records empty ones; null
    /// means it was not recorded, which proves nothing.
    /// </summary>
    public ObserverDurableSubscriptionFilters? FiltersApplied { get; init; }

    /// <summary>
    /// Gets the timeout that ended the step, when that is why it failed.
    /// </summary>
    /// <remarks>
    /// A timeout says the callee was too busy to answer, not that the events cannot be handled, so the step does not
    /// report the partition as failed. The job runs the step again and reports the partition only when it has run out
    /// of attempts - see <see cref="TransientTimeouts"/>.
    /// </remarks>
    public TransientPartitionFailure? TransientFailure { get; init; }
}
