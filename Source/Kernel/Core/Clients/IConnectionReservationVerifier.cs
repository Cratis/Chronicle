// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Shares pending cluster reservation checks on a silo without caching their results.
/// </summary>
public interface IConnectionReservationVerifier
{
    /// <summary>
    /// Checks a reservation, joining a pending check for the same connection and owner if one exists.
    /// </summary>
    /// <param name="connectionId">The connection identifier.</param>
    /// <param name="owner">The caller's identity.</param>
    /// <returns>The outcome of the deadline-bound shared check.</returns>
    Task<ConnectionAccessOutcome> Verify(string connectionId, ConnectionOwner owner);
}
