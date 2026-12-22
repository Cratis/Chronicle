// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Reducers;

/// <summary>
/// Remembers, per reducer and partition, the read model state the client last returned to the kernel.
/// </summary>
/// <remarks>
/// The kernel can answer a delivery with "initial state unchanged" instead of sending the state, meaning the state is the
/// one returned on the previous reduce of the partition. The state is kept as the JSON that was sent to the kernel, so
/// what a reducer later does with the object it was given can never change what the kernel has fingerprinted.
/// The cache is bounded and larger than the kernel's record of what it believes is cached. When full an arbitrary entry
/// is evicted; a later "unchanged" for it is answered with a failure, which makes the kernel redeliver the full state.
/// The kernel only says "unchanged" about a state returned on the same stream. A delivery of a replaced stream can still finish
/// after its replacement has returned newer state, so every entry belongs to the stream that wrote it: only that stream can read
/// it, and an older stream can neither overwrite nor forget it.
/// </remarks>
/// <param name="maxEntries">The most partitions to hold state for.</param>
internal sealed class ReducerStateCache(int maxEntries)
{
    /// <summary>
    /// The default for the most partitions held. Larger than what the kernel remembers per stream.
    /// </summary>
    internal const int DefaultMaxEntries = 100_000;

    readonly ConcurrentDictionary<(ReducerId Reducer, string Partition), Entry> _states = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ReducerStateCache"/> class with the default bound.
    /// </summary>
    internal ReducerStateCache()
        : this(DefaultMaxEntries)
    {
    }

    /// <summary>
    /// Gets the number of entries held.
    /// </summary>
    internal int Count => _states.Count;

    /// <summary>
    /// Remember the state returned for a partition. A null state forgets the partition.
    /// </summary>
    /// <param name="stream">The number of the stream the delivery came from. A replacement stream has a higher number.</param>
    /// <param name="reducer">The <see cref="ReducerId"/>.</param>
    /// <param name="partition">The partition.</param>
    /// <param name="state">The JSON of the returned state, or null if the reducer returned no state.</param>
    internal void Set(long stream, ReducerId reducer, string partition, string? state)
    {
        if (state is null)
        {
            Forget(stream, reducer, partition);
            return;
        }

        var key = (reducer, partition);
        if (!_states.ContainsKey(key) && _states.Count >= maxEntries)
        {
            foreach (var existing in _states.Keys)
            {
                _states.TryRemove(existing, out _);
                break;
            }
        }

        _states.AddOrUpdate(
            key,
            (_, written) => written,
            (_, existing, written) => existing.Stream > written.Stream ? existing : written,
            new Entry(stream, state));
    }

    /// <summary>
    /// Try to get the state returned for a partition on its previous reduce.
    /// </summary>
    /// <param name="stream">The number of the stream the delivery came from. A replacement stream has a higher number.</param>
    /// <param name="reducer">The <see cref="ReducerId"/>.</param>
    /// <param name="partition">The partition.</param>
    /// <param name="state">The JSON of the state, when there is one.</param>
    /// <returns>True if there is a cached state.</returns>
    internal bool TryGet(long stream, ReducerId reducer, string partition, out string? state)
    {
        if (_states.TryGetValue((reducer, partition), out var entry) && entry.Stream == stream)
        {
            state = entry.State;
            return true;
        }

        state = null;
        return false;
    }

    /// <summary>
    /// Forget the state of a partition.
    /// </summary>
    /// <param name="stream">The number of the stream the delivery came from. A replacement stream has a higher number.</param>
    /// <param name="reducer">The <see cref="ReducerId"/>.</param>
    /// <param name="partition">The partition.</param>
    internal void Forget(long stream, ReducerId reducer, string partition)
    {
        var key = (reducer, partition);
        while (_states.TryGetValue(key, out var entry) && entry.Stream <= stream)
        {
            // Removes only the entry just inspected, so one written meanwhile by a newer stream survives.
            if (_states.TryRemove(new(key, entry)))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Forget the state of every partition of a reducer.
    /// </summary>
    /// <param name="stream">The number of the stream the delivery came from. A replacement stream has a higher number.</param>
    /// <param name="reducer">The <see cref="ReducerId"/>.</param>
    internal void ForgetAll(long stream, ReducerId reducer)
    {
        foreach (var key in _states.Keys.Where(_ => _.Reducer == reducer))
        {
            Forget(stream, key.Reducer, key.Partition);
        }
    }

    readonly record struct Entry(long Stream, string State);
}
