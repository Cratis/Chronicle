// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Services;
using ContractReplayState = Cratis.Chronicle.Contracts.Observation.ReplayState;
using ObservationOrigin = Cratis.Chronicle.Contracts.Observation.ObservationOrigin;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Represents the message from the server for handling a reduce operation.
/// </summary>
/// <param name="Partition">The partition that was observed. Null when the message carries a page.</param>
/// <param name="InitialState">The initial state.</param>
/// <param name="Events">The events to reduce.</param>
/// <param name="ReplayState">The replay state for this message.</param>
/// <param name="DeliveryId">The stream-local delivery identifier to echo in the result. Zero identifies a legacy delivery.</param>
/// <param name="DeliverWithinMilliseconds">How many milliseconds, counted from when the client receives the message, the kernel waits for its result. Zero means no deadline.</param>
/// <param name="Partitions">The events and initial states as a page of partitions, instead of <paramref name="Partition"/>, <paramref name="InitialState"/> and <paramref name="Events"/> for a client that enabled page delivery.</param>
/// <param name="Origin">The path the events came from.</param>
/// <param name="InitialStateUnchanged">Whether the initial state is unchanged since the client last reduced the partition. When true, <paramref name="InitialState"/> is null and the client uses the state it returned on that reduce. Only set for a client that enabled state caching.</param>
/// <param name="TraceParent">The W3C trace parent for this delivery, if available.</param>
/// <remarks>
/// A client that only gets to the message after the delivery deadline has passed can answer it as failed straight away:
/// the kernel has already given up on it and redelivers the events on the partition's next attempt.
/// </remarks>
[WireContract]
internal record ReduceOperationMessage(
    string? Partition,
    string? InitialState,
    IList<AppendedEvent> Events,
    ContractReplayState ReplayState,
    ulong DeliveryId,
    ulong DeliverWithinMilliseconds,
    IList<ReducerPartition> Partitions,
    ObservationOrigin Origin,
    bool InitialStateUnchanged,
    string? TraceParent = null);
