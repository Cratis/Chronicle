// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Coalesces concurrent reservation checks for the same connection and owner on this silo.
/// </summary>
/// <param name="grainFactory">The cluster grain factory.</param>
/// <param name="options">The configured cluster response timeout.</param>
/// <param name="timeProvider">The clock for the shared deadline, or the system clock.</param>
internal sealed class ConnectionReservationVerifier(
    IGrainFactory grainFactory,
    IOptions<ChronicleOptions> options,
    TimeProvider? timeProvider = null) : IConnectionReservationVerifier
{
    readonly ConcurrentDictionary<(string ConnectionId, ConnectionOwner Owner), Lazy<Task<ConnectionAccessOutcome>>> _pending = new();
    readonly TimeSpan _timeout = options.Value.Clustering.ResponseTimeout;
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc/>
    public Task<ConnectionAccessOutcome> Verify(string connectionId, ConnectionOwner owner)
    {
        // GetOrAdd can run competing factories; evaluate only the Lazy that was actually published.
        return _pending.GetOrAdd((connectionId, owner), static (key, verifier) => new(() => verifier.Check(key)), this).Value;
    }

    async Task<ConnectionAccessOutcome> Check((string ConnectionId, ConnectionOwner Owner) key)
    {
        try
        {
            return await ConnectionAccess.VerifyReservation(grainFactory, reservationVerifier: null, key, _timeout, _timeProvider, CancellationToken.None);
        }
        finally
        {
            _pending.TryRemove(key, out _);
        }
    }
}
