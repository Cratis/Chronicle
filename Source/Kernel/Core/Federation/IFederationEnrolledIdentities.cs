// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Defines the custody of the identity this kernel holds after it enrolled. The private key is only ever stored protected by
/// the operator's key-encryption key, never in plain configuration, logs or events.
/// </summary>
public interface IFederationEnrolledIdentities
{
    /// <summary>
    /// Get the identity this kernel holds.
    /// </summary>
    /// <returns>The identity, or null when this kernel is not enrolled.</returns>
    Task<FederationEnrolledIdentity?> Get();

    /// <summary>
    /// Leases the key for a retry, or stages a new key when no retry is pending.
    /// </summary>
    /// <param name="reason">What the key is for.</param>
    /// <param name="stagedAt">When a new key would be staged.</param>
    /// <param name="notBefore">Keys staged before this are outdated.</param>
    /// <param name="identitySerial">The installed identity observed at the start of the operation.</param>
    /// <returns>The caller-owned lease, or null when busy or the identity changed.</returns>
    Task<FederationPendingKeyLease?> LeasePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial);

    /// <summary>
    /// Finishes using the key without affecting other operations' leases.
    /// </summary>
    /// <param name="lease">The lease to finish.</param>
    /// <param name="discard">Whether an answer ended the attempt and the key can be discarded.</param>
    /// <returns>Awaitable task.</returns>
    Task CompletePendingKey(FederationPendingKeyLease lease, bool discard);

    /// <summary>
    /// Installs the identity issued for a pending key while its lease is still valid.
    /// </summary>
    /// <param name="lease">The pending key lease used in the request.</param>
    /// <param name="certificate">The issued certificate.</param>
    /// <param name="authority">The authority certificate.</param>
    /// <param name="endpoint">The public endpoint of the authority.</param>
    /// <param name="reason">Why the certificate was issued.</param>
    /// <returns>Whether the identity was installed.</returns>
    Task<bool> Install(FederationPendingKeyLease lease, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason);
}
