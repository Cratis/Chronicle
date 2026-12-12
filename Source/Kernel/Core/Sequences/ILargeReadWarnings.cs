// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Reports unpaged event replies that exceed a configured warning threshold.
/// </summary>
public interface ILargeReadWarnings
{
    /// <summary>
    /// Counts an oversized reply and warns if the operation has not already warned within the last minute.
    /// </summary>
    /// <param name="operation">The unpaged query operation.</param>
    /// <param name="eventStore">The event store read from.</param>
    /// <param name="namespace">The namespace read from.</param>
    /// <param name="eventSequenceId">The event sequence read from.</param>
    /// <param name="requestedFrom">The requested inclusive lower bound.</param>
    /// <param name="reply">The events being returned to the caller.</param>
    /// <param name="eventSourceFiltered">Whether the query specified an event source filter.</param>
    /// <param name="eventTypesFiltered">Whether the query specified event type filters.</param>
    void Check(string operation, string eventStore, string @namespace, string eventSequenceId, ulong requestedFrom, IReadOnlyList<AppendedEvent> reply, bool eventSourceFiltered, bool eventTypesFiltered);
}
