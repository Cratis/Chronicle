// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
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
    /// Get the key pair kept for an enrollment or renewal that was not answered yet, so the retry presents the same certificate request.
    /// </summary>
    /// <param name="reason">What the key is for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
    /// <param name="notBefore">Keys staged before this are outdated: they are deleted and not returned.</param>
    /// <returns>The key, or null when none is pending for the reason. The caller owns it.</returns>
    Task<ECDsa?> GetPendingKey(string reason, DateTimeOffset notBefore);

    /// <summary>
    /// Keep a freshly generated key pair until the request made with it is answered. The private key is protected exactly like an installed one.
    /// </summary>
    /// <param name="key">The key pair.</param>
    /// <param name="reason">What it is for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
    /// <param name="stagedAt">When it was generated.</param>
    /// <returns>Awaitable task.</returns>
    Task StagePendingKey(ECDsa key, string reason, DateTimeOffset stagedAt);

    /// <summary>
    /// Delete the pending key pair, if there is one.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task ClearPendingKey();

    /// <summary>
    /// Store a new identity, replacing the previous one. It takes effect without a restart. It also deletes the pending key pair.
    /// </summary>
    /// <param name="key">The private key of the certificate.</param>
    /// <param name="certificate">The issued certificate.</param>
    /// <param name="authority">The authority certificate.</param>
    /// <param name="endpoint">The public endpoint of the authority.</param>
    /// <param name="reason">Why it is stored, see <see cref="FederationIssuanceReasons"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task Install(ECDsa key, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason);
}
