// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Identifies a delivery's write to one read model row.
/// </summary>
/// <param name="Writer">The projection and event sequence that own the write.</param>
/// <param name="Partition">The partition of the event that caused the write.</param>
/// <param name="SequenceNumber">The position of that event.</param>
/// <param name="ReplayEpoch">The replay attempt, or null for a live or catch-up delivery.</param>
/// <param name="Write">The kind of write performed for the event.</param>
public sealed record SinkWriteClaim(
    ProjectionSinkWriter Writer,
    Key Partition,
    EventSequenceNumber SequenceNumber,
    ReplayEpoch? ReplayEpoch,
    SinkClaimedWrite Write)
{
    /// <inheritdoc/>
    public override string ToString() => nameof(SinkWriteClaim);
}
