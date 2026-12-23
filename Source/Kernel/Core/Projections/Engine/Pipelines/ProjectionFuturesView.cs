// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Represents one consistent observation of a projection's pending futures.
/// </summary>
/// <param name="Stamp">The <see cref="ProjectionFuturesStamp"/> the list belongs to.</param>
/// <param name="Futures">The pending futures.</param>
/// <param name="Converted">The converted events of the futures, keyed by future identifier.</param>
public sealed record ProjectionFuturesView(
    ProjectionFuturesStamp? Stamp,
    IReadOnlyList<ProjectionFuture> Futures,
    ConcurrentDictionary<ProjectionFutureId, AppendedEvent> Converted)
{
    /// <summary>
    /// The held parent keys, by sequence number first, so that everything read from one event can be dropped together.
    /// A parent key can hold a released personal value: it stays in memory and is never stored, logged or sent.
    /// </summary>
    readonly ConcurrentDictionary<EventSequenceNumber, ConcurrentDictionary<ProjectionFutureId, Key>> _parentKeys = new();

    /// <summary>Gets the parent key held for a future that waits as a reference.</summary>
    /// <param name="future">The waiting future.</param>
    /// <returns>The held parent key, or null when the event must be read.</returns>
    internal Key? ParentKeyFor(ProjectionFuture future) =>
        _parentKeys.TryGetValue(future.Event.Context.SequenceNumber, out var keys) && keys.TryGetValue(future.Id, out var key) ? key : null;

    /// <summary>Holds the parent key of a future whose parent does not exist yet.</summary>
    /// <param name="future">The waiting future.</param>
    /// <param name="parentKey">The parent key read from its event.</param>
    internal void HoldParentKey(ProjectionFuture future, Key parentKey) =>
        _parentKeys.GetOrAdd(future.Event.Context.SequenceNumber, _ => new())[future.Id] = parentKey;

    /// <summary>Drops the parent keys read from an event, so that the event is read again.</summary>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    internal void DropParentKeys(EventSequenceNumber sequenceNumber) => _parentKeys.TryRemove(sequenceNumber, out _);
}
