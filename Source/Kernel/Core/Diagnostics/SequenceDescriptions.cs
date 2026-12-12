// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// Describes event sequence numbers for diagnostics with a bounded log size.
/// </summary>
internal static class SequenceDescriptions
{
    const int Edge = 5;

    /// <summary>
    /// Describes the sequence numbers of a batch: every sequence for a small batch, otherwise the count with the first and last five.
    /// </summary>
    /// <param name="events">The events of the batch.</param>
    /// <returns>The description.</returns>
    internal static string Of(IReadOnlyList<AppendedEvent> events)
    {
        var sequences = events.Select(@event => @event.Context.SequenceNumber.Value).ToArray();
        if (sequences.Length <= Edge * 2) return $"{sequences.Length} [{string.Join(',', sequences)}]";
        return $"{sequences.Length} [first {string.Join(',', sequences.Take(Edge))} ... last {string.Join(',', sequences.Skip(sequences.Length - Edge))}]";
    }
}
