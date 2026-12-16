// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The range of one partition's events a live queue discarded instead of delivering when the observer's lane was closed.
/// </summary>
/// <param name="Partition">The partition the events belong to.</param>
/// <param name="First">The <see cref="EventSequenceNumber"/> of the first discarded event of interest to the observer.</param>
/// <param name="Last">The <see cref="EventSequenceNumber"/> of the last discarded event of interest to the observer.</param>
[GenerateSerializer]
public sealed record DiscardedLiveDelivery(
    [property: Id(0)] Key Partition,
    [property: Id(1)] EventSequenceNumber First,
    [property: Id(2)] EventSequenceNumber Last)
{
    /// <summary>
    /// Gets the exact discarded positions on ordinary leave. Unlike a spill, only an event passed by another partition's job needs repair.
    /// </summary>
    [Id(3)]
    public IReadOnlyList<EventSequenceNumber>? CheckPartitionJobAdvanceFor { get; init; }
}
