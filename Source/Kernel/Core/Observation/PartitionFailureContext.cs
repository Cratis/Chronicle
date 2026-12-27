// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Carries internal recovery policy and optional original delivery context for a failed attempt.
/// </summary>
/// <param name="Policy">The webhook recovery policy; the default retries normally.</param>
/// <param name="DeliveryFence">The optional original delivery identity and deadline.</param>
/// <param name="ReplayEpoch">The replay operation that made the delivery, or null for live and catch-up deliveries.</param>
/// <param name="ReplayUpTo">The last event the replay was bounded to, or null when it was not bounded.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.PartitionFailureContext")]
public readonly record struct PartitionFailureContext(
    [Id(0)] WebhookDeliveryFailurePolicy Policy = WebhookDeliveryFailurePolicy.Retry,
    [Id(1)] DeliveryFenceContext? DeliveryFence = null,
    [Id(2)] ReplayEpoch? ReplayEpoch = null,
    [Id(3)] EventSequenceNumber? ReplayUpTo = null)
{
    /// <summary>
    /// Gets the lifecycle-scoped HTTP 410 report.
    /// </summary>
    [Id(4)]
    public WebhookGoneDelivery? WebhookGone { get; init; }

    /// <summary>Gets the retry start token held by the reporting retry.</summary>
    [Id(5)]
    public Guid? RecoveryToken { get; init; }

    /// <summary>Gets the job that replayed the partition, if the report came from a replay rather than a retry.</summary>
    [Id(6)]
    public JobId? ReplayJobId { get; init; }

    /// <summary>Gets a value indicating whether delivery was refused solely because another partition failed.</summary>
    [Id(7)]
    public bool IsRefusalOnly { get; init; }
}
