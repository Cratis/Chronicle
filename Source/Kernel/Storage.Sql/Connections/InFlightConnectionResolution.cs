// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Connections;

namespace Cratis.Chronicle.Storage.Sql.Connections;

/// <summary>
/// Shares pending connection resolution without caching its result.
/// </summary>
/// <typeparam name="TKey">The key identifying the resolution request.</typeparam>
internal sealed class InFlightConnectionResolution<TKey>
    where TKey : notnull
{
    readonly ConcurrentDictionary<TKey, Flight> _pending = new();

    /// <summary>
    /// Joins a pending resolution or starts a new one.
    /// </summary>
    /// <param name="key">The request key.</param>
    /// <param name="resolve">Starts the resolution when no resolution is pending.</param>
    /// <returns>The shared resolution task.</returns>
    internal Task<ResolvedConnection> Resolve(TKey key, Func<Task<ResolvedConnection>> resolve) =>
        _pending.GetOrAdd(key, static (key, state) => new(state.Owner, key, state.Resolve), (Owner: this, Resolve: resolve)).Result.Value;

    /// <summary>
    /// Detaches a pending resolution so new callers do not join it after invalidation.
    /// </summary>
    /// <param name="key">The request key.</param>
    internal void Invalidate(TKey key) => _pending.TryRemove(key, out _);

    sealed class Flight
    {
        internal Flight(InFlightConnectionResolution<TKey> owner, TKey key, Func<Task<ResolvedConnection>> resolve) =>
            Result = new(async () =>
            {
                try
                {
                    return await resolve().ConfigureAwait(false);
                }
                finally
                {
                    owner._pending.TryRemove(KeyValuePair.Create(key, this));
                }
            });

        internal Lazy<Task<ResolvedConnection>> Result { get; }
    }
}
