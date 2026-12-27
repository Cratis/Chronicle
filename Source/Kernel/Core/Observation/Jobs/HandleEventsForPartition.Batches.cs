// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

public partial class HandleEventsForPartition
{
    /// <summary>
    /// The progress a performing step keeps track of, shared with the handlers that end it.
    /// </summary>
    sealed class PerformProgress
    {
        public EventSequenceNumber LastHandled { get; set; } = EventSequenceNumber.Unavailable;

        public EventSequenceNumber LastAttempted { get; set; } = EventSequenceNumber.Unavailable;

        public EventSequenceNumber LastScanned { get; set; } = EventSequenceNumber.Unavailable;

        public bool AllReadEventsAcknowledged { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether new event types can join the range while the step runs.
        /// </summary>
        public bool IsWildcard { get; set; }

        /// <summary>
        /// Gets or sets the last registry snapshot checked for newly registered types.
        /// </summary>
        public IEnumerable<EventTypeSchema>? LastComparedEventTypes { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether a rebuild replaced or removed the stored read model.
        /// </summary>
        public bool ReadModelReplaced { get; set; }

        /// <summary>
        /// Gets or sets the rebuild the batches belong to, or null when they are handled onto the stored read model.
        /// </summary>
        public PartitionRebuild? Rebuild { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the batch is delivered as several calls, so that a position already attempted
        /// must survive a failure to report it.
        /// </summary>
        public bool Sliced { get; set; }

        /// <summary>
        /// Gets the attempted event position to preserve if failure reporting itself fails on a sliced batch.
        /// </summary>
        public EventSequenceNumber? AttemptedFailure => Sliced && LastAttempted.IsActualValue ? LastAttempted : null;
    }

    /// <summary>
    /// What a step needs to deliver the batches of one run to its subscriber.
    /// </summary>
    /// <param name="State">The state the step was performed with.</param>
    /// <param name="Events">The cursor over the events to deliver.</param>
    /// <param name="Context">The context handed to the subscriber.</param>
    /// <param name="Timeout">How long the subscriber has to answer a call.</param>
    /// <param name="NonRedactionEventTypeIds">The ids of the event types read that are not redactions.</param>
    /// <param name="Filters">The observer's filters, if any.</param>
    /// <param name="LegacyCallBounds">The bounds of one call to a client without page delivery; unbounded when calls are not split.</param>
    sealed record DeliveryPlan(
        HandleEventsForPartitionState State,
        BoundedEventCursor Events,
        ObserverSubscriberContext Context,
        TimeSpan Timeout,
        HashSet<EventTypeId> NonRedactionEventTypeIds,
        ObserverFilters? Filters,
        PageBounds LegacyCallBounds);

    /// <summary>
    /// What the subscriber answered for one batch, and the events it was given.
    /// </summary>
    /// <param name="Result">The subscriber's answer.</param>
    /// <param name="HandledEvents">The events the subscriber was given.</param>
    /// <param name="Dispatched">The events read for the call, before preparation; null when it is the cursor's current batch.</param>
    sealed record ObservedBatch(ObserverSubscriberResult Result, AppendedEvent[] HandledEvents, IEnumerable<AppendedEvent>? Dispatched = null);

    /// <summary>
    /// Why a batch failed.
    /// </summary>
    /// <param name="Messages">The failure messages.</param>
    /// <param name="StackTrace">The stack trace.</param>
    /// <param name="Kind">The kind of failure.</param>
    /// <param name="Policy">The delivery recovery policy.</param>
    /// <param name="WebhookGone">The lifecycle-scoped HTTP 410 report.</param>
    /// <param name="IsRefusalOnly">Whether delivery was refused solely because another partition failed.</param>
    sealed record BatchFailure(
        string[] Messages,
        string StackTrace,
        FailureKind Kind,
        WebhookDeliveryFailurePolicy Policy = WebhookDeliveryFailurePolicy.Retry,
        WebhookGoneDelivery? WebhookGone = null,
        bool IsRefusalOnly = false);

    /// <summary>
    /// What came of applying one batch: carry on, stop with a result, or fail the batch.
    /// </summary>
    /// <param name="Result">The result that ends the step, if the batch ends it.</param>
    /// <param name="Failure">The failure that is to be reported, if the batch failed.</param>
    sealed record BatchOutcome(JobStepResult? Result = null, BatchFailure? Failure = null)
    {
        public static BatchOutcome Continue { get; } = new();

        public static BatchOutcome Stop(JobStepResult result) => new(Result: result);

        public static BatchOutcome Fail(BatchFailure failure) => new(Failure: failure);
    }
}
