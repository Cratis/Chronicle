// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserverBehindCheck"/>.
/// </summary>
/// <remarks>
/// The cursors are read before the tails. An event appended in between is then part of the tail but not of the cursor, so
/// the observer is found behind once more than it needed to be; the other order could miss it. A redaction stands in for
/// the event type it redacted, so it is part of what every observer of types looks at.
/// </remarks>
/// <param name="storage">The <see cref="IStorage"/> the cursors are read from.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> the event sequences are reached through for their tails.</param>
public class ObserverBehindCheck(IStorage storage, IGrainFactory grainFactory) : IObserverBehindCheck
{
    /// <inheritdoc/>
    public Task<ObserverBehindCheckResult> Check(EventSequenceKey eventSequence, IReadOnlyCollection<ObserverBehindCheckCandidate> candidates) =>
        Check(eventSequence, candidates, new TailReads());

    /// <summary>
    /// Checks the eligible stored cursors, sharing tail lookups with other checks in the pass.
    /// </summary>
    /// <param name="eventSequence">The event sequence being checked.</param>
    /// <param name="candidates">The observers to check.</param>
    /// <param name="reads">The tail lookups for this pass.</param>
    /// <returns>Which observers are behind, unverified or up to date.</returns>
    internal async Task<ObserverBehindCheckResult> Check(
        EventSequenceKey eventSequence,
        IReadOnlyCollection<ObserverBehindCheckCandidate> candidates,
        TailReads reads)
    {
        if (candidates.Count == 0)
        {
            return new([], [], 0);
        }

        var cursors = await storage
            .GetEventStore(eventSequence.EventStore)
            .GetNamespace(eventSequence.Namespace)
            .Observers
            .GetNextEventSequenceNumbers(eventSequence.EventSequenceId);
        return await Check(eventSequence, candidates, cursors, reads);
    }

    /// <summary>
    /// Checks a supplied cursor snapshot, which can include observers with no durable subscription.
    /// </summary>
    /// <param name="eventSequence">The event sequence being checked.</param>
    /// <param name="candidates">The observers to check.</param>
    /// <param name="cursors">The stored cursors to compare.</param>
    /// <param name="reads">The tail lookups for this pass.</param>
    /// <returns>Which observers are behind, unverified or up to date.</returns>
    internal async Task<ObserverBehindCheckResult> Check(
        EventSequenceKey eventSequence,
        IReadOnlyCollection<ObserverBehindCheckCandidate> candidates,
        IReadOnlyDictionary<ObserverId, EventSequenceNumber> cursors,
        TailReads reads)
    {
        var comparable = candidates
            .Where(candidate => cursors.TryGetValue(candidate.ObserverKey.ObserverId, out var cursor) && cursor.IsActualValue)
            .ToArray();
        var tails = await ReadTails(grainFactory.GetGrain<IEventSequence>(eventSequence), comparable, reads);

        var behind = new List<ObserverKey>();
        var unverified = new List<ObserverKey>();
        var upToDate = 0;
        foreach (var candidate in candidates)
        {
            if (!cursors.TryGetValue(candidate.ObserverKey.ObserverId, out var cursor) || !cursor.IsActualValue)
            {
                unverified.Add(candidate.ObserverKey);
            }
            else if (tails.HasEventsFrom(candidate, cursor))
            {
                behind.Add(candidate.ObserverKey);
            }
            else
            {
                upToDate++;
            }
        }

        return new(behind, unverified, upToDate);
    }

    static async Task<Tails> ReadTails(IEventSequence eventSequence, ObserverBehindCheckCandidate[] candidates, TailReads reads)
    {
        if (candidates.Length == 0)
        {
            return new(new Dictionary<EventTypeId, EventSequenceNumber>(), EventSequenceNumber.Unavailable);
        }

        var typeIds = candidates
            .Where(candidate => !candidate.AllEventTypes)
            .SelectMany(candidate => candidate.EventTypes.Ids)
            .Append(GlobalEventTypes.Redaction)
            .Distinct()
            .ToArray();

        var perType = candidates.All(candidate => candidate.AllEventTypes)
            ? new Dictionary<EventTypeId, EventSequenceNumber>()
            : await ReadTailPerEventType(eventSequence, typeIds, reads);
        var tail = candidates.Any(candidate => candidate.AllEventTypes)
            ? await reads.WholeSequence(eventSequence)
            : EventSequenceNumber.Unavailable;
        return new(perType, tail);
    }

    static async Task<Dictionary<EventTypeId, EventSequenceNumber>> ReadTailPerEventType(IEventSequence eventSequence, EventTypeId[] typeIds, TailReads reads)
    {
        var tails = await Task.WhenAll(typeIds.Select(typeId => reads.ForEventType(eventSequence, typeId)));
        return typeIds.Zip(tails).ToDictionary(pair => pair.First, pair => pair.Second);
    }

    /// <summary>
    /// Shares each tail read (including failures) between checks of one event sequence in the same pass.
    /// </summary>
    internal sealed class TailReads
    {
        readonly Dictionary<EventTypeId, Task<EventSequenceNumber>> _perType = [];
        Task<EventSequenceNumber>? _wholeSequence;

        /// <summary>
        /// Gets the tail of the whole sequence, reading it at most once.
        /// </summary>
        /// <param name="eventSequence">The sequence to check.</param>
        /// <returns>The task for the whole-sequence tail.</returns>
        internal Task<EventSequenceNumber> WholeSequence(IEventSequence eventSequence) =>
            _wholeSequence ??= ReadWholeSequence(eventSequence);

        /// <summary>
        /// Gets the tail for an event type, reading it at most once.
        /// </summary>
        /// <param name="eventSequence">The sequence to check.</param>
        /// <param name="id">The event type.</param>
        /// <returns>The task for the event type's tail.</returns>
        internal Task<EventSequenceNumber> ForEventType(IEventSequence eventSequence, EventTypeId id)
        {
            if (!_perType.TryGetValue(id, out var read))
            {
                read = ReadForEventType(eventSequence, id);
                _perType.Add(id, read);
            }

            return read;
        }

        static async Task<EventSequenceNumber> ReadWholeSequence(IEventSequence eventSequence) =>
            await eventSequence.GetTailSequenceNumber();

        static async Task<EventSequenceNumber> ReadForEventType(IEventSequence eventSequence, EventTypeId id) =>
            await eventSequence.GetTailSequenceNumberForEventTypes([new EventType(id, EventTypeGeneration.First)]);
    }

    /// <summary>
    /// The tails of an event sequence that the cursors are compared with.
    /// </summary>
    /// <param name="PerEventType">The sequence number of the last event of each event type that was looked up.</param>
    /// <param name="Tail">The sequence number of the last event of the sequence, or unavailable when it was not looked up.</param>
    sealed record Tails(IReadOnlyDictionary<EventTypeId, EventSequenceNumber> PerEventType, EventSequenceNumber Tail)
    {
        public bool HasEventsFrom(ObserverBehindCheckCandidate candidate, EventSequenceNumber cursor)
        {
            if (candidate.AllEventTypes)
            {
                return Tail.IsActualValue && Tail >= cursor;
            }

            return candidate.EventTypes.Ids.Append(GlobalEventTypes.Redaction).Any(typeId =>
                PerEventType.TryGetValue(typeId, out var tail) && tail.IsActualValue && tail >= cursor);
        }
    }
}
