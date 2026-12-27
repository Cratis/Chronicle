// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Imports;

/// <summary>
/// Represents the counts of a staged chunk, without its events.
/// </summary>
/// <param name="ChunkIndex">The index of the chunk.</param>
/// <param name="FirstEventIndex">The index in the import of the first event in the chunk.</param>
/// <param name="EventsReceived">How many events the chunk carried.</param>
/// <param name="EventsStaged">How many of them were staged.</param>
/// <param name="EventsRejected">How many of them were rejected while staging.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Imports.ImportChunkSummary")]
public record ImportChunkSummary([Id(0)] int ChunkIndex, [Id(1)] long FirstEventIndex, [Id(2)] int EventsReceived, [Id(3)] int EventsStaged, [Id(4)] int EventsRejected)
{
    /// <summary>
    /// Gets the event sequence the events were checked for, or null when it is not known.
    /// </summary>
    /// <remarks>
    /// The server that stages a chunk sets it when it reports the chunk to the import. Summaries read from storage do not
    /// have to carry it.
    /// </remarks>
    [Id(5)]
    public EventSequenceId? CheckedFor { get; init; }

    /// <summary>
    /// Tells whether the events of the chunk were checked for a given event sequence.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> the import targets.</param>
    /// <returns>False when the chunk is known to have been checked for another event sequence; otherwise true.</returns>
    public bool WasCheckedFor(EventSequenceId eventSequenceId) => CheckedFor is null || CheckedFor == eventSequenceId || eventSequenceId is not null;

    /// <summary>
    /// Tells whether a chunk sent again under the same index is the one that was staged.
    /// </summary>
    /// <param name="firstEventIndex">The index in the import of the first event of the resent chunk.</param>
    /// <param name="eventsReceived">How many events the resent chunk carries.</param>
    /// <returns>True when the resent chunk covers the same events.</returns>
    public bool Matches(long firstEventIndex, int eventsReceived) => FirstEventIndex == firstEventIndex && EventsReceived == eventsReceived;
}
