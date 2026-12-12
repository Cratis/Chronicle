// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

#pragma warning disable CA1849, MA0042 // MongoDB breaks the Orleans task model internally, so it won't return to the task scheduler

/// <summary>
/// Represents an implementation of <see cref="IEventCursor"/> for handling events from event sequence.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventCursor"/> class.
/// </remarks>
/// <param name="converter"><see cref="IEventConverter"/> to convert event types.</param>
/// <param name="innerCursor">The underlying MongoDB cursor.</param>
/// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
public class EventCursor(
    IEventConverter converter,
    IAsyncCursor<Event>? innerCursor,
    CancellationToken cancellationToken = default) : IEventCursor
{
    readonly IEventConverter _converter = converter;
    readonly IAsyncCursor<Event>? _innerCursor = innerCursor;
    readonly CancellationToken _cancellationToken = cancellationToken;

    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <summary>Gets the recorder for events handed out by this cursor.</summary>
    internal EventReadBatchMetrics? ReadBatchMetrics { get; init; }

    /// <summary>Gets the storage operation that opened this cursor.</summary>
    internal string ReadOperation { get; init; } = EventReadBatchMetrics.Other;

    /// <inheritdoc/>
    public async Task<bool> MoveNext()
    {
        if (_innerCursor is null) return false;
        if (_cancellationToken.IsCancellationRequested) return false;

        var result = await _innerCursor.MoveNextAsync(_cancellationToken);
        if (_innerCursor.Current is not null)
        {
            var events = await Task.WhenAll(_innerCursor.Current.Select(_converter.ToAppendedEvent));
            Current = events;
            if (result)
            {
                ReadBatchMetrics?.Record(ReadOperation, EventReadBatchMetrics.MongoDB, events.Length);
            }
        }
        else
        {
            Current = [];
        }
        return result;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _innerCursor?.Dispose();
    }
}
