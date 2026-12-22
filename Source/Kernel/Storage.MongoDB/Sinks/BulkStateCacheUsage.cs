// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Tracks each cached state's estimated size under the sink's bulk lock, exposing atomic totals to the meter.
/// </summary>
internal sealed class BulkStateCacheUsage
{
    /// <summary>Per-entry allowance for cache, key, watermark and accounting slots.</summary>
    const int EntryOverhead = 128;

    /// <summary>Per-entry allowance for the lazy child lookup index.</summary>
    const int ChildIndexOverhead = 64;

    const int MaximumDepth = 32;

    readonly Dictionary<string, long> _sizes = new(StringComparer.Ordinal);
    long _entries;
    long _estimatedBytes;

    /// <summary>Gets the number of cached states.</summary>
    internal long Entries => Volatile.Read(ref _entries);

    /// <summary>Gets the estimated bytes retained by the cached states and their indexes.</summary>
    internal long EstimatedBytes => Volatile.Read(ref _estimatedBytes);

    /// <summary>Records a new, replaced or edited state.</summary>
    /// <param name="cacheKey">The state's cache key.</param>
    /// <param name="state">The state retained in the cache.</param>
    internal void Record(string cacheKey, ExpandoObject state)
    {
        var size = EntryOverhead + ChildIndexOverhead + StringSize(cacheKey) + EstimateState(state);
        var previous = _sizes.GetValueOrDefault(cacheKey);
        _sizes[cacheKey] = size;
        Interlocked.Add(ref _estimatedBytes, size - previous);
        Volatile.Write(ref _entries, _sizes.Count);
    }

    /// <summary>Subtracts the estimate recorded for an evicted state.</summary>
    /// <param name="cacheKey">The evicted cache key.</param>
    internal void Remove(string cacheKey)
    {
        if (_sizes.Remove(cacheKey, out var size))
        {
            Interlocked.Add(ref _estimatedBytes, -size);
            Volatile.Write(ref _entries, _sizes.Count);
        }
    }

    /// <summary>Discards all recorded sizes and resets both totals.</summary>
    internal void Clear()
    {
        _sizes.Clear();
        Volatile.Write(ref _estimatedBytes, 0);
        Volatile.Write(ref _entries, 0);
    }

    static long EstimateState(ExpandoObject state)
    {
        try
        {
            return EstimateValue(state, MaximumDepth);
        }
        catch (InvalidOperationException)
        {
            // Readers can hold and edit a cached state; a concurrent collection edit must not fail a write.
            return 32;
        }
    }

    static long EstimateValue(object? value, int depth) => value switch
    {
        null => 0,
        string text => StringSize(text),
        byte[] bytes => 24L + bytes.Length,
        IDictionary<string, object?> properties when depth > 0 => EstimateProperties(properties, depth - 1),
        IList items when depth > 0 => EstimateItems(items, depth - 1),
        _ => 32 // Approximate a boxed scalar or an opaque value.
    };

    static long EstimateProperties(IDictionary<string, object?> properties, int depth)
    {
        var size = 48L;
        foreach (var (name, value) in properties)
        {
            size += 16 + StringSize(name) + EstimateValue(value, depth);
        }

        return size;
    }

    static long EstimateItems(IList items, int depth)
    {
        var size = 32L;
        foreach (var item in items)
        {
            size += 8 + EstimateValue(item, depth);
        }

        return size;
    }

    static long StringSize(string text) => 24 + (2L * text.Length);
}
