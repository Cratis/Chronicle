// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Concurrency;

/// <summary>
/// Represents the origin a rehearsal or branch validates concurrency against when it has no matching events of its own.
/// </summary>
/// <remarks>
/// A rehearsal sees its origin live, so the origin's current tail counts. A branch sees its origin as it was at the fork
/// point, so only origin events up to the fork count; the branch's own events are numbered after the fork.
/// </remarks>
/// <param name="Storage">The <see cref="IEventSequenceStorage"/> of the origin.</param>
/// <param name="Until">The last origin sequence number that counts, or null when the origin is seen live.</param>
public record ConcurrencyOrigin(IEventSequenceStorage Storage, EventSequenceNumber? Until)
{
    /// <summary>
    /// Get the tail sequence number of the origin events matching a scope, as the rehearsal or branch sees the origin.
    /// </summary>
    /// <param name="eventTypes">Optional event types to match.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to match.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to match.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to match.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to match.</param>
    /// <returns>The tail <see cref="EventSequenceNumber"/>, or <see cref="EventSequenceNumber.Unavailable"/> when nothing matches.</returns>
    public async Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes,
        EventSourceId? eventSourceId,
        EventSourceType? eventSourceType,
        EventStreamId? eventStreamId,
        EventStreamType? eventStreamType)
    {
        if (Until is { IsActualValue: false })
        {
            return EventSequenceNumber.Unavailable;
        }

        var types = eventTypes?.ToArray();
        var tail = await Storage.GetTailSequenceNumber(types, eventSourceId, eventSourceType, eventStreamId, eventStreamType);
        if (Until is null || !tail.IsActualValue || tail.Value <= Until.Value)
        {
            return tail;
        }

        // The origin moved on after the fork for this scope, which is rare; find the last match up to the fork.
        using var cursor = await Storage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types);
        var last = EventSequenceNumber.Unavailable;
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                if (@event.Context.SequenceNumber.Value > Until.Value)
                {
                    return last;
                }

                last = @event.Context.SequenceNumber;
            }
        }

        return last;
    }
}
