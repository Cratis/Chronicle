// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Arc.Connections;

namespace Cratis.Chronicle.Storage.Sql.Connections;

/// <summary>
/// Shares pending connection resolution without caching its result.
/// </summary>
/// <param name="resolver">The resolver used to open connections.</param>
internal sealed class InFlightConnectionResolution(ICachingConnectionResolver resolver)
{
    static readonly ConditionalWeakTable<ICachingConnectionResolver, InFlightConnectionResolution> _byResolver = [];

    /// <summary>
    /// Pending resolutions. Target resolution also goes through the storage adapter's placement rules, so it has its own flight.
    /// </summary>
    readonly ConcurrentDictionary<(RequestKey Request, bool IdentityOnly), Flight> _pending = new();

    /// <summary>
    /// Gets the pending resolutions associated with a resolver.
    /// </summary>
    /// <param name="resolver">The resolver shared by target resolution and connection opens.</param>
    /// <returns>The corresponding pending resolutions.</returns>
    internal static InFlightConnectionResolution For(ICachingConnectionResolver resolver) =>
        _byResolver.GetValue(resolver, static resolver => new(resolver));

    /// <summary>
    /// Joins or starts the storage adapter's resolution for a target.
    /// </summary>
    /// <param name="request">The connection request.</param>
    /// <param name="resolve">Starts the storage adapter's resolution when none is pending.</param>
    /// <returns>The shared target resolution task.</returns>
    internal Task<ResolvedConnection> ResolveTarget(ConnectionRequest request, Func<Task<ResolvedConnection>> resolve) =>
        Resolve((new(request), false), resolve);

    /// <summary>
    /// Resolves the identity for an open. A caller-owned cancellation token is never used for a shared flight.
    /// </summary>
    /// <param name="request">The connection request.</param>
    /// <param name="cancellationToken">The cancellation token for the open.</param>
    /// <returns>The identity resolution task.</returns>
    internal Task<ResolvedConnection> ResolveIdentity(ConnectionRequest request, CancellationToken cancellationToken = default) =>
        cancellationToken.CanBeCanceled
            ? resolver.Resolve(request, cancellationToken)
            : Resolve((new(request), true), () => resolver.Resolve(request));

    /// <summary>
    /// Invalidates the cached resolution and detaches both kinds of pending resolution for the request.
    /// </summary>
    /// <param name="request">The connection request.</param>
    internal void Invalidate(ConnectionRequest request)
    {
        resolver.Invalidate(request);
        var key = new RequestKey(request);
        _pending.TryRemove((key, false), out _);
        _pending.TryRemove((key, true), out _);
    }

    Task<ResolvedConnection> Resolve((RequestKey Request, bool IdentityOnly) key, Func<Task<ResolvedConnection>> resolve) =>
        _pending.GetOrAdd(key, static (key, state) => new(state.Owner, key, state.Resolve), (Owner: this, Resolve: resolve)).Result.Value;

    sealed class Flight
    {
        internal Flight(InFlightConnectionResolution owner, (RequestKey Request, bool IdentityOnly) key, Func<Task<ResolvedConnection>> resolve) =>
            Result = new(async () =>
            {
                try
                {
                    // A synchronous open can join a flight that an asynchronous caller started.
                    return await Task.Run(resolve).ConfigureAwait(false);
                }
                finally
                {
                    owner._pending.TryRemove(KeyValuePair.Create(key, this));
                }
            });

        internal Lazy<Task<ResolvedConnection>> Result { get; }
    }

    /// <summary>
    /// A structural key for a <see cref="ConnectionRequest"/>; the request is a record, but its scope dictionary does not compare by content.
    /// </summary>
    /// <param name="Storage">The storage name.</param>
    /// <param name="Purpose">The connection purpose.</param>
    /// <param name="Scope">The scope entries, ordered by key.</param>
    sealed record RequestKey(string Storage, ConnectionPurpose Purpose, KeyValuePair<string, string>[] Scope)
    {
        internal RequestKey(ConnectionRequest request)
            : this(request.Storage, request.Purpose, [.. request.Scope.OrderBy(pair => pair.Key, StringComparer.Ordinal)])
        {
        }

        public bool Equals(RequestKey? other) =>
            other is not null && Storage == other.Storage && Purpose == other.Purpose && Scope.AsSpan().SequenceEqual(other.Scope);

        public override int GetHashCode()
        {
            var hash = default(HashCode);
            hash.Add(Storage);
            hash.Add(Purpose);
            foreach (var pair in Scope)
            {
                hash.Add(pair);
            }

            return hash.ToHashCode();
        }
    }
}
