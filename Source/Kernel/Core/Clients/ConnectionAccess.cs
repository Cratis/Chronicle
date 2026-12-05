// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Verifies access to a connection without acquiring or renewing ownership.
/// </summary>
public static class ConnectionAccess
{
    /// <summary>
    /// Checks local ownership first, then the cluster reservation on a local miss.
    /// </summary>
    /// <param name="ownership">The receiving silo's ownership index.</param>
    /// <param name="grainFactory">The cluster grain factory.</param>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="owner">The caller's identity.</param>
    /// <param name="timeout">The maximum time to wait for the cluster.</param>
    /// <param name="timeProvider">The clock for the timeout, or the system clock.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The access outcome. Local hits complete synchronously without allocating.</returns>
    public static ValueTask<ConnectionAccessOutcome> Verify(
        this IConnectionOwnership ownership,
        IGrainFactory grainFactory,
        string connectionId,
        ConnectionOwner owner,
        TimeSpan timeout,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default) =>
        ownership.Verify(grainFactory, null, connectionId, owner, timeout, timeProvider, cancellationToken);

    /// <summary>
    /// Checks local ownership first, optionally sharing a pending reservation check on a local miss.
    /// </summary>
    /// <param name="ownership">The receiving silo's ownership index.</param>
    /// <param name="grainFactory">The cluster grain factory.</param>
    /// <param name="reservationVerifier">The silo's shared reservation verifier, or null for a direct check.</param>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="owner">The caller's identity.</param>
    /// <param name="timeout">The maximum time to wait for the cluster.</param>
    /// <param name="timeProvider">The clock for the timeout, or the system clock.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The access outcome.</returns>
    internal static ValueTask<ConnectionAccessOutcome> Verify(
        this IConnectionOwnership ownership,
        IGrainFactory grainFactory,
        IConnectionReservationVerifier? reservationVerifier,
        string connectionId,
        ConnectionOwner owner,
        TimeSpan timeout,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        if (ownership.IsOwnedBy(connectionId, owner)) return new(ConnectionAccessOutcome.Granted);
        if (string.IsNullOrEmpty(connectionId) || owner.IsUnidentified) return new(ConnectionAccessOutcome.Denied);
        return VerifyReservation(grainFactory, reservationVerifier, (connectionId, owner), timeout, timeProvider ?? TimeProvider.System, cancellationToken);
    }

    /// <summary>
    /// Resolves the reservation, with a deadline and cancellation for this wait only.
    /// </summary>
    /// <param name="grainFactory">The cluster grain factory.</param>
    /// <param name="reservationVerifier">The silo's shared reservation verifier, or null for a direct check.</param>
    /// <param name="key">The connection identifier and its asserted owner.</param>
    /// <param name="timeout">The maximum time to wait for the cluster.</param>
    /// <param name="timeProvider">The clock for the timeout.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The access outcome.</returns>
    internal static async ValueTask<ConnectionAccessOutcome> VerifyReservation(
        IGrainFactory grainFactory,
        IConnectionReservationVerifier? reservationVerifier,
        (string ConnectionId, ConnectionOwner Owner) key,
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        try
        {
            if (reservationVerifier is not null)
            {
                return await reservationVerifier.Verify(key.ConnectionId, key.Owner).WaitAsync(timeout, timeProvider, cancellationToken);
            }

            var held = await grainFactory.GetGrain<IConnectionReservation>(key.ConnectionId)
                .IsHeldBy(key.Owner).WaitAsync(timeout, timeProvider, cancellationToken);
            return held ? ConnectionAccessOutcome.Granted : ConnectionAccessOutcome.Denied;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Includes timeouts, unavailable activations and mixed-version method dispatch failures. Never claim here.
            return ConnectionAccessOutcome.Unverifiable;
        }
    }
}
