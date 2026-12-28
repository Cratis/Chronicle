// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents what can be shown about a parked <see cref="ProjectionFuture"/>, without its content or anything that identifies whose data it is.
/// </summary>
/// <param name="Id">The identifier of the parked future.</param>
/// <param name="SequenceNumber">The sequence number of the event.</param>
/// <param name="EventType">The type of the event.</param>
/// <param name="EventSequenceId">The event sequence the event was read from, or null when it is not stored.</param>
/// <param name="Reason">Why the future was parked.</param>
/// <param name="ParkedAt">When the future was parked.</param>
/// <param name="Created">When the future was created or last re-admitted.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Projections.ParkedFutureListing")]
public record ParkedFutureListing(
    [property: Id(0)] ProjectionFutureId Id,
    [property: Id(1)] EventSequenceNumber SequenceNumber,
    [property: Id(2)] EventType EventType,
    [property: Id(3)] EventSequenceId? EventSequenceId,
    [property: Id(4)] ParkReason Reason,
    [property: Id(5)] DateTimeOffset ParkedAt,
    [property: Id(6)] DateTimeOffset Created)
{
    /// <summary>
    /// Gets why the future stays parked for a projection that reads a given event sequence.
    /// </summary>
    /// <param name="current">The event sequence the projection reads now.</param>
    /// <returns><see cref="ParkReason.EventSequenceChanged"/> when the future refers to another sequence; otherwise the stored reason.</returns>
    public ParkReason GetReasonFor(EventSequenceId current) =>
        EventSequenceId is not null && EventSequenceId != current ? ParkReason.EventSequenceChanged : Reason;
}
