// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Compares waiting children stored as copies with the event sequence of the projection, reading each sequence number at most once in a resolution pass.
/// </summary>
/// <param name="eventSequence">The storage for the projection event sequence.</param>
/// <remarks>
/// A copy is stored without its event sequence. When the projection has moved to another event sequence, the same sequence number is another event there.
/// </remarks>
internal sealed class ProjectionFutureCopies(IEventSequenceStorage eventSequence)
{
    /// <summary>The most sequence numbers one read covers.</summary>
    internal const ulong NumbersPerRead = 100;

    readonly Dictionary<EventSequenceNumber, AppendedEvent?> _events = [];
    readonly HashSet<EventSequenceNumber> _attempted = [];
    bool _readOneByOne;

    /// <summary>Checks whether a future is a copy whose event sequence is not known.</summary>
    /// <param name="future">The future to check.</param>
    /// <returns>True when the copy must be compared with the event sequence; otherwise false.</returns>
    internal static bool HasUnknownSequence(ProjectionFuture future) => !future.IsReference && future.EventSequenceId is null;

    /// <summary>Checks whether a redaction replaced an event of a given type.</summary>
    /// <param name="redaction">The redaction to check.</param>
    /// <param name="eventType">The type the redacted event must have had.</param>
    /// <returns>True when the redacted event was of the type; otherwise false.</returns>
    internal static bool IsRedactionOf(AppendedEvent redaction, EventTypeId eventType) => GetRedactedEventType(redaction) == eventType;

    /// <summary>Gets the type of the event a redaction replaced.</summary>
    /// <param name="redaction">The redaction to read.</param>
    /// <returns>The type, or null when the redaction does not tell it.</returns>
    internal static EventTypeId? GetRedactedEventType(AppendedEvent redaction) =>
        ((IDictionary<string, object?>)redaction.Content).TryGetValue(RedactionEventContent.OriginalEventTypeField, out var original) &&
        original is string id && !string.IsNullOrWhiteSpace(id)
            ? new EventTypeId(id)
            : null;

    /// <summary>Checks whether the event of a copy was read, alone or together with others, or an attempt was made to read it, in this pass.</summary>
    /// <param name="future">The copy to check.</param>
    /// <returns>True when a read was made; otherwise false.</returns>
    internal bool HasRead(ProjectionFuture future) => HasUnknownSequence(future) &&
        (_attempted.Contains(future.Event.Context.SequenceNumber) || _events.ContainsKey(future.Event.Context.SequenceNumber));

    /// <summary>Compares a copy with the event at its sequence number.</summary>
    /// <param name="future">The copy to compare.</param>
    /// <param name="waiting">The futures still waiting, used to read events for the same parent together.</param>
    /// <returns>What the event sequence holds.</returns>
    /// <exception cref="MissingEventForProjectionFuture">There is no event at the sequence number.</exception>
    internal async Task<ProjectionFutureCopyOrigin> Compare(ProjectionFuture future, IEnumerable<ProjectionFuture> waiting)
    {
        var copy = future.Event.Context;
        if (!_events.TryGetValue(copy.SequenceNumber, out var stored))
        {
            await Read(future, waiting);
            stored = _events[copy.SequenceNumber];
        }

        // A missing event may come back, so this is never remembered as another event.
        var context = stored?.Context ?? throw new MissingEventForProjectionFuture(copy.SequenceNumber);
        if (context.EventSourceId != copy.EventSourceId)
        {
            return ProjectionFutureCopyOrigin.AnotherEvent;
        }

        if (context.EventType.Id == GlobalEventTypes.Redaction)
        {
            return IsRedactionOf(stored, copy.EventType.Id) ? ProjectionFutureCopyOrigin.RedactedEvent : ProjectionFutureCopyOrigin.AnotherEvent;
        }

        // The generation is not compared: the copy can be of an older generation than the one stored after an upgrade.
        return context.EventType.Id == copy.EventType.Id ? ProjectionFutureCopyOrigin.SameEvent : ProjectionFutureCopyOrigin.AnotherEvent;
    }

    static bool WaitsForTheSameParent(ProjectionFuture future, ProjectionFuture other) =>
        future.ParentPath == other.ParentPath && KeyValueEquality.AreEqual(future.ParentKey.Value, other.ParentKey.Value);

    async Task Read(ProjectionFuture future, IEnumerable<ProjectionFuture> waiting)
    {
        var first = future.Event.Context.SequenceNumber;
        _attempted.Add(first);
        HashSet<EventSequenceNumber> wanted = _readOneByOne ? [first] : [first, .. NumbersReleasedWith(future, waiting)];
        try
        {
            await ReadRange(first, wanted);
        }
        catch when (wanted.Count > 1)
        {
            // One event that cannot be read must not keep the others waiting.
            _readOneByOne = true;
            await ReadRange(first, [first]);
        }
    }

    IEnumerable<EventSequenceNumber> NumbersReleasedWith(ProjectionFuture future, IEnumerable<ProjectionFuture> waiting)
    {
        var first = future.Event.Context.SequenceNumber.Value;
        return waiting
            .Where(other =>
                HasUnknownSequence(other) &&
                other.Event.Context.SequenceNumber.Value > first &&
                other.Event.Context.SequenceNumber.Value - first < NumbersPerRead &&
                !_events.ContainsKey(other.Event.Context.SequenceNumber) &&
                WaitsForTheSameParent(future, other))
            .Select(other => other.Event.Context.SequenceNumber);
    }

    async Task ReadRange(EventSequenceNumber first, HashSet<EventSequenceNumber> wanted)
    {
        var found = new Dictionary<EventSequenceNumber, AppendedEvent>();
        using var cursor = await eventSequence.GetRange(first, wanted.Max(number => number.Value));
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current.Where(@event => wanted.Contains(@event.Context.SequenceNumber)))
            {
                found[@event.Context.SequenceNumber] = @event;
            }
        }

        foreach (var number in wanted)
        {
            _events[number] = found.GetValueOrDefault(number);
        }
    }
}
