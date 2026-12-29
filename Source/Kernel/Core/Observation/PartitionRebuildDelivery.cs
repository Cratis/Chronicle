// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents a delivery that rebuilds the read model of one partition away from the stored one.
/// </summary>
/// <param name="After">The last event the subscriber must already have folded, or <see cref="EventSequenceNumber.Unavailable"/> to start over with an empty read model.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.PartitionRebuildDelivery")]
public record PartitionRebuildDelivery([Id(0)] EventSequenceNumber After)
{
    /// <summary>
    /// Gets the last event sequence number the finished read model covers. Null while there is more to fold.
    /// </summary>
    /// <remarks>
    /// A commit delivers the last folded event again, because an older subscriber fails on an empty delivery.
    /// </remarks>
    [Id(1)]
    public EventSequenceNumber? CommitAt { get; init; }
}
