// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Decides what a failed delivery handled and where it failed.
/// </summary>
/// <remarks>
/// A failed delivery has at least one event that was not handled. A subscriber that reports the last delivered event as handled
/// contradicts that, and starting the retry after that event would lose it. The last delivered event is then the failed one.
/// </remarks>
internal static class FailedDelivery
{
    /// <summary>
    /// Get the last event a failed delivery can be trusted to have handled.
    /// </summary>
    /// <param name="reported">The last handled event the subscriber reported.</param>
    /// <param name="delivered">The events that were delivered, in sequence order.</param>
    /// <returns>The last handled event, or <see cref="EventSequenceNumber.Unavailable"/> when none was handled.</returns>
    internal static EventSequenceNumber LastHandled(EventSequenceNumber reported, IReadOnlyList<AppendedEvent> delivered)
    {
        if (reported == EventSequenceNumber.Unavailable || delivered.Count == 0 || reported < delivered[^1].Context.SequenceNumber)
        {
            return reported;
        }

        return delivered.Count > 1 ? delivered[^2].Context.SequenceNumber : EventSequenceNumber.Unavailable;
    }

    /// <summary>
    /// Get the event a failed delivery failed at.
    /// </summary>
    /// <param name="lastHandled">The last handled event, from <see cref="LastHandled"/>.</param>
    /// <param name="delivered">The events that were delivered, in sequence order.</param>
    /// <returns>The first delivered event after the last handled one, or the first delivered event when none was handled.</returns>
    internal static EventSequenceNumber Position(EventSequenceNumber lastHandled, IReadOnlyList<AppendedEvent> delivered) =>
        (delivered.FirstOrDefault(_ => lastHandled.IsActualValue && _.Context.SequenceNumber > lastHandled) ?? delivered[0]).Context.SequenceNumber;
}
