// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;
using CorrelationId = Cratis.Execution.CorrelationId;

namespace Cratis.Chronicle.Benchmarks.SqlEventStorage;

public partial class EventSequenceStorageBenchmark
{
    NativeEventWrites? _nativeWrites;
    EventEntry? _lastNativeRow;
    EventSequenceDbContext? _writeContext;

    /// <summary>Appends one event with binary COPY or SqlBulkCopy, according to the provider.</summary>
    /// <returns>The append task.</returns>
    [Benchmark]
    public Task AppendNativeBulkSingle() => AppendNative(1, bulk: true);

    /// <summary>Appends one hundred events with binary COPY or SqlBulkCopy, according to the provider.</summary>
    /// <returns>The append task.</returns>
    [Benchmark]
    public Task AppendNativeBulk100() => AppendNative(100, bulk: true);

    /// <summary>Appends one event with a parameterized INSERT.</summary>
    /// <returns>The append task.</returns>
    [Benchmark]
    public Task AppendNativeInsertSingle() => AppendNative(1, bulk: false);

    /// <summary>Appends one hundred events with a single multi-row parameterized INSERT.</summary>
    /// <returns>The append task.</returns>
    [Benchmark]
    public Task AppendNativeInsert100() => AppendNative(100, bulk: false);

    /// <summary>Builds the batch entries and tracks them in EF without writing.</summary>
    [Benchmark]
    public void AppendEfPrepare100()
    {
        using var context = _host.CreateContext();
        TrackBatch(context);
    }

    /// <summary>Checks whether any of one hundred sequence numbers are already occupied.</summary>
    /// <returns>Whether any sequence number is occupied.</returns>
    [Benchmark]
    public async Task<bool> AppendOccupiedCheck100()
    {
        var first = _next;
        _next += 100;
        var sequenceNumbers = Enumerable.Range(0, 100).Select(offset => first + (ulong)offset).ToArray();
        await using var context = _host.CreateContext();
        return await context.Events.AnyAsync(row => sequenceNumbers.Contains(row.SequenceNumber), CancellationToken);
    }

    /// <summary>Tracks one fresh batch outside measurement for the EF write-only case.</summary>
    [IterationSetup(Target = nameof(AppendEfWrite100))]
    public void PrepareEfWrite100()
    {
        _writeContext = _host.CreateContext();
        TrackBatch(_writeContext);
    }

    /// <summary>Writes an already tracked batch with EF SaveChanges, including change detection and command execution.</summary>
    /// <returns>The number of state entries written.</returns>
    [Benchmark]
    [InvocationCount(1, 1)]
    public Task<int> AppendEfWrite100() => _writeContext!.SaveChangesAsync(CancellationToken);

    /// <summary>Releases the context used by the EF write-only case.</summary>
    [IterationCleanup(Target = nameof(AppendEfWrite100))]
    public void CleanupEfWrite100()
    {
        _writeContext?.Dispose();
        _writeContext = null;
    }

    static EventEntry ToEntry(EventToAppendToStorage item) => EventEntryConverter.ToEventEntry(
        item.SequenceNumber,
        item.EventSourceType,
        item.EventSourceId,
        item.EventStreamType,
        item.EventStreamId,
        item.EventType,
        item.CorrelationId,
        item.Causation,
        item.CausedByChain,
        item.Tags,
        EventSequenceStorage.TruncateToMicrosecond(item.Occurred),
        item.GenerationalContent,
        item.ContentHashes);

    IEnumerable<EventToAppendToStorage> NextBatch(int count)
    {
        var first = _next;
        _next += (ulong)count;
        return Enumerable.Range(0, count).Select(offset => new EventToAppendToStorage(
            first + (ulong)offset, EventSourceType.Default, "benchmark-source", EventStreamType.All, EventStreamId.Default, _eventType, CorrelationId.NotSet, [], [], [], DateTimeOffset.UtcNow, Content(), "hash"));
    }

    void TrackBatch(EventSequenceDbContext context)
    {
        foreach (var item in NextBatch(100).ToArray())
        {
            context.Events.Add(ToEntry(item));
        }
    }

    async Task AppendNative(int count, bool bulk)
    {
        var events = NextBatch(count).ToArray();
        await using var context = _host.CreateContext();
        if (await IsOccupied(context, events))
        {
            throw new AppendProfileFailed("The native append encountered an occupied sequence number.");
        }

        var entries = Array.ConvertAll(events, ToEntry);
        var writer = _nativeWrites ??= new NativeEventWrites(context);
        var written = await writer.Write(context, entries, bulk, CancellationToken);
        if (written != count)
        {
            throw new AppendProfileFailed("The native append did not write the expected row count.");
        }
        _lastNativeRow = entries[^1];
    }

    Task<bool> IsOccupied(EventSequenceDbContext context, EventToAppendToStorage[] events)
    {
        if (events.Length == 1)
        {
            var sequenceNumber = events[0].SequenceNumber.Value;
            return context.Events.AnyAsync(row => row.SequenceNumber == sequenceNumber, CancellationToken);
        }

        var sequenceNumbers = Array.ConvertAll(events, item => item.SequenceNumber.Value);
        return context.Events.AnyAsync(row => sequenceNumbers.Contains(row.SequenceNumber), CancellationToken);
    }

    async Task VerifyNativeAppend()
    {
        if (_nativeWrites is not { } writer || _lastNativeRow is not { } expected)
        {
            return;
        }

        await using var context = _host.CreateContext();
        var actual = await context.Events.AsNoTracking().SingleAsync(row => row.SequenceNumber == expected.SequenceNumber);
        if (!writer.HasSameValues(expected, actual))
        {
            throw new AppendProfileFailed("The native append did not round-trip the mapped event values.");
        }
    }

    sealed class AppendProfileFailed(string message) : Exception(message);
}
