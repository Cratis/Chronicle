// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the context for an observer subscriber.
/// </summary>
/// <param name="Metadata">Optional metadata associated.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.ObserverSubscriberContext")]
public record ObserverSubscriberContext([Id(0)] object? Metadata)
{
    /// <summary>
    /// Gets the deadline after which the caller no longer accepts a result.
    /// </summary>
    [Id(1)]
    public DateTimeOffset? DeliverBy { get; init; }

    /// <summary>
    /// Gets the deadline after which the subscriber stops holding the abandoned call open.
    /// </summary>
    [Id(2)]
    public DateTimeOffset? AbandonAt { get; init; }

    /// <summary>
    /// Gets the path the events being delivered came from.
    /// </summary>
    [Id(3)]
    public ObservationOrigin Origin { get; init; }

    /// <summary>
    /// Gets the replay operation that scheduled the delivery, or null for live and catch-up deliveries.
    /// It is an input of the deterministic webhook message id (see <c language="csharp">WebhookMessageIds</c>).
    /// </summary>
    [Id(4)]
    public ReplayEpoch? ReplayEpoch { get; init; }

    /// <summary>
    /// Gets the W3C trace parent captured for a live delivery, if available.
    /// </summary>
    [Id(5)]
    public string? TraceParent { get; init; }

    /// <summary>
    /// Gets the duration after which a page subscriber may stop and answer Ok with the last event it handled.
    /// Null means handle the whole page. Reducers, reactors and webhooks ignore the budget.
    /// </summary>
    [Id(6)]
    public TimeSpan? HandlingBudget { get; init; }

    /// <summary>
    /// Gets the partition rebuild the delivery belongs to, or null for every other delivery.
    /// </summary>
    [Id(7)]
    public PartitionRebuildDelivery? Rebuild { get; init; }

    /// <summary>
    /// Gets how long is left before the caller stops accepting a result.
    /// </summary>
    /// <param name="clock">The clock.</param>
    /// <returns>The time left, zero when the deadline has passed, or null when the delivery has no deadline.</returns>
    public TimeSpan? RemainingDeliveryTime(TimeProvider clock)
    {
        if (DeliverBy is not { } deliverBy) return null;
        var remaining = deliverBy - clock.GetUtcNow();
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    /// <summary>
    /// Adds fresh deadlines for this dispatch, leaving disabled deliveries unbounded.
    /// </summary>
    /// <param name="timeout">The caller's timeout.</param>
    /// <param name="hold">The abandoned delivery hold.</param>
    /// <param name="clock">The clock.</param>
    /// <returns>The context for this dispatch.</returns>
    public ObserverSubscriberContext WithDeadlines(TimeSpan timeout, TimeSpan hold, TimeProvider clock) =>
        timeout > TimeSpan.Zero && hold > TimeSpan.Zero
            ? this with { DeliverBy = clock.GetUtcNow() + timeout, AbandonAt = clock.GetUtcNow() + timeout + hold }
            : this with { DeliverBy = null, AbandonAt = null };

    /// <summary>Gets whether this delivery retries a failed partition, or null for older senders.</summary>
    [Id(8)]
    public bool? RetriesFailedPartition { get; init; }

    /// <summary>Gets the position captured before the retry step first delivered.</summary>
    [Id(9)]
    public EventSequenceNumber? RetryPosition { get; init; }

    /// <summary>Gets the destination whose position was read, or null for an unknown result.</summary>
    [Id(10)]
    public string? RetryPositionDestination { get; init; }
}
