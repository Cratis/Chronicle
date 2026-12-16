// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Defines the single cluster-wide slot for the pending federation enrollment or renewal key.
/// </summary>
public interface IFederationPendingKeys : IGrainWithStringKey
{
    /// <summary>
    /// The grain key.
    /// </summary>
    const string Key = "pending-identity";

    /// <summary>
    /// Leases the staged key to one operation, deleting keys that no longer apply.
    /// </summary>
    /// <param name="reason">What the key is for.</param>
    /// <param name="notBefore">Keys staged before this instant are expired.</param>
    /// <param name="identitySerial">The installed identity observed at the start of the operation.</param>
    /// <param name="operationId">The operation requesting the lease.</param>
    /// <returns>The acquired key, or whether the operation may stage a new key.</returns>
    Task<FederationPendingKeyAcquisition> Acquire(string reason, DateTimeOffset notBefore, string? identitySerial, string operationId);

    /// <summary>
    /// Stages and leases a key if the identity still matches and no other operation has staged one.
    /// </summary>
    /// <param name="pending">The protected key state, bound to the identity observed by the caller.</param>
    /// <param name="operationId">The operation requesting the lease.</param>
    /// <returns>The leased key, or null when refused.</returns>
    Task<FederationPendingKeyState?> Stage(FederationPendingKeyState pending, string operationId);

    /// <summary>
    /// Installs an issued identity only while the caller still owns the lease.
    /// </summary>
    /// <param name="stagingId">The key used in the request.</param>
    /// <param name="operationId">The operation that made the request.</param>
    /// <param name="installed">The identity to append, with the private key already protected.</param>
    /// <returns>Whether the identity was installed.</returns>
    Task<bool> Install(string stagingId, string operationId, FederationIdentityInstalled installed);

    /// <summary>
    /// Finishes a lease without changing a slot owned by another attempt.
    /// </summary>
    /// <param name="stagingId">The key used in the request.</param>
    /// <param name="operationId">The operation that made the request.</param>
    /// <param name="discard">Whether to delete the key or leave it available for an unanswered request to retry.</param>
    /// <returns>Awaitable task.</returns>
    Task Complete(string stagingId, string operationId, bool discard);
}
