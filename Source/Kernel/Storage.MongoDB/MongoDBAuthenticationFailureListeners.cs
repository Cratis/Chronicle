// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Tracks the scopes listening for each client's authentication failures without retaining scopes or credentials.
/// </summary>
internal sealed class MongoDBAuthenticationFailureListeners
{
    readonly Lock _lock = new();
    readonly ConditionalWeakTable<MongoDBAuthenticationFailureListener, HashSet<Bucket>> _registered = [];

    /// <summary>
    /// Registers a listener for a client once.
    /// </summary>
    /// <param name="bucket">The registrations for the client.</param>
    /// <param name="listener">The scope's listener.</param>
    public void Register(Bucket bucket, MongoDBAuthenticationFailureListener listener)
    {
        lock (_lock)
        {
            if (_registered.GetOrCreateValue(listener).Add(bucket))
            {
                bucket.Listeners.Add(new(listener));
            }
        }
    }

    /// <summary>
    /// Unregisters a released scope from its clients.
    /// </summary>
    /// <param name="listener">The released scope's listener.</param>
    public void Unregister(MongoDBAuthenticationFailureListener listener)
    {
        lock (_lock)
        {
            if (_registered.TryGetValue(listener, out var buckets))
            {
                foreach (var bucket in buckets)
                {
                    Remove(bucket, listener);
                }

                _registered.Remove(listener);
            }
        }
    }

    /// <summary>
    /// Removes all registrations for a retired client.
    /// </summary>
    /// <param name="bucket">The registrations for the retired client.</param>
    public void Retire(Bucket bucket)
    {
        lock (_lock)
        {
            foreach (var weak in bucket.Listeners)
            {
                if (weak.TryGetTarget(out var listener) && _registered.TryGetValue(listener, out var buckets))
                {
                    buckets.Remove(bucket);
                    if (buckets.Count == 0)
                    {
                        _registered.Remove(listener);
                    }
                }
            }

            bucket.Listeners.Clear();
        }
    }

    /// <summary>
    /// Takes a snapshot of the registrations for a client and prunes dead listeners.
    /// </summary>
    /// <param name="bucket">The registrations for the client.</param>
    /// <returns>The live listeners.</returns>
    public IReadOnlyList<MongoDBAuthenticationFailureListener> For(Bucket bucket)
    {
        lock (_lock)
        {
            bucket.Listeners.RemoveAll(weak => !weak.TryGetTarget(out _));
            return [.. bucket.Listeners.Select(weak => weak.TryGetTarget(out var listener) ? listener : null).OfType<MongoDBAuthenticationFailureListener>()];
        }
    }

    static void Remove(Bucket bucket, MongoDBAuthenticationFailureListener listener) =>
        bucket.Listeners.RemoveAll(weak => !weak.TryGetTarget(out var target) || ReferenceEquals(target, listener));

    /// <summary>
    /// The registrations of a single client lifetime, with no reference back to its settings.
    /// </summary>
    internal sealed class Bucket
    {
        /// <summary>
        /// Gets the weak registrations, accessed only under the registry lock.
        /// </summary>
        internal List<WeakReference<MongoDBAuthenticationFailureListener>> Listeners { get; } = [];
    }
}
