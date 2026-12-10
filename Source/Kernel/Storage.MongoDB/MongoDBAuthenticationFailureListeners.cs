// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Tracks which <see cref="MongoDBAuthenticationFailureListener"/> share which client, without keeping them alive.
/// </summary>
/// <remarks>
/// A scope is registered under one client identity at a time: registering it under a new identity, for example after
/// its sign-in details rotated, removes it from the old one, so a failure on the old client cannot touch it.
/// Registrations are weak, so scopes that are no longer used drop out.
/// </remarks>
internal sealed class MongoDBAuthenticationFailureListeners
{
    readonly Lock _lock = new();
    readonly Dictionary<MongoDBClientIdentity, List<WeakReference<MongoDBAuthenticationFailureListener>>> _listeners = [];
    readonly ConditionalWeakTable<MongoDBAuthenticationFailureListener, MongoDBClientIdentity> _registered = [];

    /// <summary>
    /// Register a listener for a client identity, moving it away from any identity it was registered under before.
    /// </summary>
    /// <param name="identity">The <see cref="MongoDBClientIdentity"/> of the client.</param>
    /// <param name="listener">The <see cref="MongoDBAuthenticationFailureListener"/> to notify.</param>
    public void Register(MongoDBClientIdentity identity, MongoDBAuthenticationFailureListener listener)
    {
        lock (_lock)
        {
            if (_registered.TryGetValue(listener, out var previous))
            {
                if (previous == identity)
                {
                    return;
                }

                Remove(previous, listener);
                _registered.Remove(listener);
            }

            _registered.Add(listener, identity);
            if (!_listeners.TryGetValue(identity, out var list))
            {
                _listeners[identity] = list = [];
            }

            list.Add(new(listener));
        }
    }

    /// <summary>
    /// Get the live listeners of a client identity.
    /// </summary>
    /// <param name="identity">The <see cref="MongoDBClientIdentity"/> of the client.</param>
    /// <returns>A snapshot of the listeners.</returns>
    public IReadOnlyList<MongoDBAuthenticationFailureListener> For(MongoDBClientIdentity identity)
    {
        lock (_lock)
        {
            if (!_listeners.TryGetValue(identity, out var list))
            {
                return [];
            }

            list.RemoveAll(weak => !weak.TryGetTarget(out _));
            if (list.Count == 0)
            {
                _listeners.Remove(identity);
                return [];
            }

            return [.. list.Select(weak => weak.TryGetTarget(out var listener) ? listener : null).OfType<MongoDBAuthenticationFailureListener>()];
        }
    }

    void Remove(MongoDBClientIdentity identity, MongoDBAuthenticationFailureListener listener)
    {
        if (!_listeners.TryGetValue(identity, out var list))
        {
            return;
        }

        list.RemoveAll(weak => !weak.TryGetTarget(out var target) || ReferenceEquals(target, listener));
        if (list.Count == 0)
        {
            _listeners.Remove(identity);
        }
    }
}
