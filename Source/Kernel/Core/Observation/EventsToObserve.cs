// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Services;
using ContractReplayState = Cratis.Chronicle.Contracts.Observation.ReplayState;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the payload when observing an event sequence.
/// </summary>
/// <param name="Partition">The partition to observe. Null when the message carries a page.</param>
/// <param name="Events">The events to observe.</param>
/// <param name="ReplayState">The replay state for this message.</param>
/// <param name="DeliveryId">The stream-local delivery identifier to echo in the result. Zero identifies a legacy delivery.</param>
/// <param name="DeliverWithinMilliseconds">How many milliseconds, counted from when the client receives the message, the kernel waits for its result. Zero means no deadline.</param>
/// <param name="Partitions">The events as a page of partitions, instead of <paramref name="Partition"/> and <paramref name="Events"/> for a client that enabled page delivery.</param>
/// <param name="Origin">The path the events came from.</param>
/// <param name="TraceParent">The W3C trace parent for this delivery, if available.</param>
/// <remarks>
/// A client that only gets to the message after the delivery deadline has passed can answer it as failed straight away:
/// the kernel has already given up on it and redelivers the events on the partition's next attempt. The deadline is
/// relative rather than a point in time so the client's clock does not have to agree with the kernel's.
/// </remarks>
[WireContract]
internal record EventsToObserve(
    string? Partition,
    IList<AppendedEvent> Events,
    ContractReplayState ReplayState,
    ulong DeliveryId,
    ulong DeliverWithinMilliseconds,
    IList<PartitionEvents> Partitions,
    ObservationOrigin Origin,
    string? TraceParent = null);
