// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Represents an <see cref="IEventCursor"/> over a set of events that has already been read into memory.
/// </summary>
/// <param name="events">The events the cursor yields, in the order they should be observed.</param>
/// <remarks>
/// Use this when the result set is already bounded - a single page, for instance - and the order it was
/// read in must be preserved. Cursors that re-query the backing store are free to impose their own order.
/// </remarks>
public sealed class MaterializedEventCursor(IReadOnlyList<AppendedEvent> events) : IEventCursor
{
    bool _moved;

    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <summary>Gets the recorder for events handed out by this cursor.</summary>
    internal EventReadBatchMetrics? ReadBatchMetrics { get; init; }

    /// <summary>Gets the storage operation that opened this cursor.</summary>
    internal string ReadOperation { get; init; } = EventReadBatchMetrics.Other;

    /// <summary>Gets the kind of storage that read these events.</summary>
    internal string StorageKind { get; init; } = string.Empty;

    /// <inheritdoc/>
    public Task<bool> MoveNext()
    {
        if (_moved)
        {
            Current = [];
            return Task.FromResult(false);
        }

        _moved = true;
        Current = events;
        ReadBatchMetrics?.Record(ReadOperation, StorageKind, events.Count);

        return Task.FromResult(events.Count > 0);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
