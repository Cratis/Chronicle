// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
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
    /// The held attempts, by sequence number first, so that everything read from one event can be dropped together.
    /// </summary>
    readonly ConcurrentDictionary<EventSequenceNumber, ConcurrentDictionary<ProjectionFutureId, HeldFutureAttempt>> _attempts = new();

    /// <summary>
    /// The event sequence each copy was found not to belong to. The answer only holds for that sequence.
    /// </summary>
    readonly ConcurrentDictionary<ProjectionFutureId, EventSequenceId> _notFrom = new();

    /// <summary>Gets the attempt held for a future that waits as a reference.</summary>
    /// <param name="future">The waiting future.</param>
    /// <returns>The held attempt, or null when the event must be read.</returns>
    internal HeldFutureAttempt? AttemptFor(ProjectionFuture future) =>
        _attempts.TryGetValue(future.Event.Context.SequenceNumber, out var attempts) && attempts.TryGetValue(future.Id, out var attempt) ? attempt : null;

    /// <summary>Holds an attempt that left a future waiting.</summary>
    /// <param name="future">The waiting future.</param>
    /// <param name="attempt">The attempt to hold.</param>
    internal void Hold(ProjectionFuture future, HeldFutureAttempt attempt) =>
        _attempts.GetOrAdd(future.Event.Context.SequenceNumber, _ => new())[future.Id] = attempt;

    /// <summary>Checks whether a copy was found not to belong to an event sequence.</summary>
    /// <param name="future">The waiting future.</param>
    /// <param name="eventSequenceId">The event sequence the projection reads.</param>
    /// <returns>True when the copy is known to be from another event sequence; otherwise false.</returns>
    internal bool IsFromAnotherSequence(ProjectionFuture future, EventSequenceId eventSequenceId) =>
        _notFrom.TryGetValue(future.Id, out var notFrom) && notFrom == eventSequenceId;

    /// <summary>Remembers that a copy does not belong to an event sequence.</summary>
    /// <param name="future">The waiting future.</param>
    /// <param name="eventSequenceId">The event sequence the projection reads.</param>
    internal void RememberAnotherSequence(ProjectionFuture future, EventSequenceId eventSequenceId) => _notFrom[future.Id] = eventSequenceId;

    /// <summary>Carries over what is known about a future from an earlier view.</summary>
    /// <param name="previous">The earlier view.</param>
    /// <param name="future">The waiting future.</param>
    internal void CarryOver(ProjectionFuturesView previous, ProjectionFuture future)
    {
        if (previous.AttemptFor(future) is { } attempt)
        {
            Hold(future, attempt);
        }

        if (previous._notFrom.TryGetValue(future.Id, out var notFrom))
        {
            _notFrom[future.Id] = notFrom;
        }
    }

    /// <summary>Drops the attempts made with an event, so that the event is read again.</summary>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    internal void DropAttempts(EventSequenceNumber sequenceNumber) => _attempts.TryRemove(sequenceNumber, out _);

    /// <summary>Drops the attempts that have been held for their whole <see cref="HeldFutureAttempt.Lifetime"/>.</summary>
    /// <param name="now">The current time.</param>
    internal void DropExpiredAttempts(DateTimeOffset now)
    {
        foreach (var (sequenceNumber, attempts) in _attempts)
        {
            foreach (var attempt in attempts.Where(attempt => now - attempt.Value.ReadAt >= attempt.Value.Lifetime))
            {
                attempts.TryRemove(attempt);
            }

            if (attempts.IsEmpty)
            {
                _attempts.TryRemove(sequenceNumber, out _);
            }
        }
    }
}
