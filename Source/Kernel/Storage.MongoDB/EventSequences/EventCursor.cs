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
    IReadOnlyList<Event>? _driverBatch;
    int _nextEventIndex;

    /// <inheritdoc/>
    public IEnumerable<AppendedEvent> Current { get; private set; } = [];

    /// <summary>Gets the recorder for events handed out by this cursor.</summary>
    internal EventReadBatchMetrics? ReadBatchMetrics { get; init; }

    /// <summary>Gets the storage operation that opened this cursor.</summary>
    internal string ReadOperation { get; init; } = EventReadBatchMetrics.Other;

    /// <summary>
    /// Gets the estimated byte budget for conversion, or zero or less to preserve driver batches.
    /// </summary>
    internal long MaxBytesPerReadBatch { get; init; }

    /// <summary>
    /// Gets the estimated stored-content bytes for the last batch handed out, or null if not estimated.
    /// </summary>
    internal long? LastBatchEstimatedBytes { get; private set; }

    /// <inheritdoc/>
    public async Task<bool> MoveNext()
    {
        if (_innerCursor is null) return false;
        if (_cancellationToken.IsCancellationRequested) return false;

        return MaxBytesPerReadBatch > 0
            ? await MoveNextBounded(_innerCursor)
            : await MoveNextDriverBatch(_innerCursor);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _driverBatch = null;
        _innerCursor?.Dispose();
    }

    async Task<bool> MoveNextDriverBatch(IAsyncCursor<Event> cursor)
    {
        var result = await cursor.MoveNextAsync(_cancellationToken);
        if (cursor.Current is not null)
        {
            var events = await Task.WhenAll(cursor.Current.Select(_converter.ToAppendedEvent));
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

    async Task<bool> MoveNextBounded(IAsyncCursor<Event> cursor)
    {
        Current = [];
        var batch = _driverBatch ??= await ReadNonEmptyDriverBatch(cursor);
        if (batch is null)
        {
            return false;
        }

        var start = _nextEventIndex;
        var (end, estimatedBytes) = SelectBatch(batch, start);
        var conversions = new Task<AppendedEvent>[end - start];
        for (var i = start; i < end; i++)
        {
            conversions[i - start] = _converter.ToAppendedEvent(batch[i]);
        }

        var events = await Task.WhenAll(conversions);
        _driverBatch = end < batch.Count ? batch : null;
        _nextEventIndex = _driverBatch is null ? 0 : end;
        Current = events;
        LastBatchEstimatedBytes = estimatedBytes;
        ReadBatchMetrics?.Record(ReadOperation, EventReadBatchMetrics.MongoDB, events.Length);
        return true;
    }

    async Task<IReadOnlyList<Event>?> ReadNonEmptyDriverBatch(IAsyncCursor<Event> cursor)
    {
        while (!_cancellationToken.IsCancellationRequested && await cursor.MoveNextAsync(_cancellationToken))
        {
            var batch = cursor.Current switch
            {
                IReadOnlyList<Event> list => list,
                { } events => events.ToArray(),
                _ => Array.Empty<Event>()
            };
            if (batch.Count > 0)
            {
                return batch;
            }
        }
        return null;
    }

    (int End, long EstimatedBytes) SelectBatch(IReadOnlyList<Event> batch, int start)
    {
        var end = start;
        var bytes = 0L;
        while (end < batch.Count && bytes < MaxBytesPerReadBatch)
        {
            var nextBytes = EventContentSizeEstimate.Estimate(batch[end]);
            if (end > start && nextBytes > MaxBytesPerReadBatch - bytes)
            {
                break;
            }

            bytes += nextBytes;
            end++;
        }
        return (end, bytes);
    }
}
