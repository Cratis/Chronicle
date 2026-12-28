// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents a result object after calling a <see cref="IObserverSubscriber"/>.
/// </summary>
/// <param name="State">The <see cref="ObserverSubscriberState"/>.</param>
/// <param name="LastSuccessfulObservation">The <see cref="EventSequenceNumber"/> of the last successful observation.</param>
/// <param name="ExceptionMessages">Any exception messages associated with the call.</param>
/// <param name="ExceptionStackTrace">Any exception stack trace associated with the call.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.ObserverSubscriberResult")]
public record ObserverSubscriberResult([Id(0)] ObserverSubscriberState State, [Id(1)] EventSequenceNumber LastSuccessfulObservation, [Id(2)] IEnumerable<string> ExceptionMessages, [Id(3)] string ExceptionStackTrace)
{
    /// <summary>The durable failure reason used when a newer read model prevented a retry from writing.</summary>
    internal const string RefusedRetryReason = "Replay the observer, or clear the failure to accept the read model as it is; the failure stays if the event could not be replayed.";

    /// <summary>
    /// Gets the partition of the event at <see cref="FailedAt"/>, when the subscriber knows it.
    /// </summary>
    [Id(4)]
    public Key? FailedPartition { get; init; }

    /// <summary>
    /// Gets the sequence number of the first failing event. It can be earlier than the delivered events when a buffered write failed.
    /// </summary>
    [Id(5)]
    public EventSequenceNumber FailedAt { get; init; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets the durable deadline when delivery is deferred.
    /// </summary>
    [Id(6)]
    public PartitionDeferral? Deferral { get; init; }

    /// <summary>
    /// Gets the kernel delivery recovery policy, independently of the persisted failure classification.
    /// </summary>
    [Id(7)]
    public WebhookDeliveryFailurePolicy FailurePolicy { get; init; } = WebhookDeliveryFailurePolicy.Retry;

    /// <summary>
    /// Gets the lifecycle-scoped HTTP 410 report.
    /// </summary>
    [Id(8)]
    public WebhookGoneDelivery? WebhookGone { get; init; }

    /// <summary>
    /// Gets what the subscriber did with the partition rebuild the delivery belonged to.
    /// </summary>
    [Id(9)]
    public PartitionRebuildAnswer Rebuild { get; init; }

    /// <summary>
    /// Gets the first event a retry could not apply and the stored position that prevented its write, if known.
    /// </summary>
    [Id(10)]
    public (EventSequenceNumber Event, EventSequenceNumber StoredPosition)? RefusedRetry { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <see cref="ObserverSubscriberResult"/> indicates that any event was successfully handled.
    /// </summary>
    public bool HandledAnyEvents => LastSuccessfulObservation != EventSequenceNumber.Unavailable;

    /// <summary>
    /// The result that represents a ok observer call.
    /// </summary>
    /// <param name="lastSuccessfulObservation">The <see cref="EventSequenceNumber"/> of the last successful observation.</param>
    /// <returns>The result object to use.</returns>
    public static ObserverSubscriberResult Ok(EventSequenceNumber lastSuccessfulObservation) => new(ObserverSubscriberState.Ok, lastSuccessfulObservation, [], string.Empty);

    /// <summary>
    /// The result that represents a failed observer.
    /// </summary>
    /// <param name="lastSuccessfulObservation">The <see cref="EventSequenceNumber"/> of the last successful observation.</param>
    /// <returns>The result object to use.</returns>
    public static ObserverSubscriberResult Failed(EventSequenceNumber lastSuccessfulObservation) => new(ObserverSubscriberState.Failed, lastSuccessfulObservation, [], string.Empty);

    /// <summary>
    /// The result that represents a failed observer.
    /// </summary>
    /// <param name="lastSuccessfulObservation">The <see cref="EventSequenceNumber"/> of the last successful observation.</param>
    /// <param name="reason">The reason it failed.</param>
    /// <returns>The result object to use.</returns>
    public static ObserverSubscriberResult Failed(EventSequenceNumber lastSuccessfulObservation, string reason) => new(ObserverSubscriberState.Failed, lastSuccessfulObservation, [reason], string.Empty);

    /// <summary>
    /// The result that represents a disconnected observer.
    /// </summary>
    /// <returns>The result object to use.</returns>
    public static ObserverSubscriberResult Disconnected() => new(ObserverSubscriberState.Disconnected, EventSequenceNumber.Unavailable, [], string.Empty);
}
