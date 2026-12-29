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
    /// <exception cref="FederationIdentityUnreadable">An identity is installed, but its private key cannot be unwrapped with the key-encryption key.</exception>
    /// <exception cref="FederationKeyEncryptionKeyUnavailable">There is no key-encryption key to unwrap the private key with.</exception>
    Task<FederationEnrolledIdentity?> Get();

    /// <summary>
    /// Get the key pair kept for an enrollment or renewal that was not answered yet, so the retry presents the same certificate request.
    /// </summary>
    /// <param name="reason">What the key is for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
    /// <param name="notBefore">Keys staged before this are outdated and are no longer reused.</param>
    /// <param name="identitySerial">The installed identity revision the attempt is for, or null before enrollment.</param>
    /// <returns>The pending key and staging id, or null when there is no current pending key. The caller owns the key.</returns>
    /// <exception cref="InvalidFederationEnrollment">The current staging cannot be read or is for another operation.</exception>
    Task<(ECDsa Key, string StagingId)?> GetPendingKey(string reason, DateTimeOffset notBefore, string? identitySerial);

    /// <summary>
    /// Stage a fresh key pair and return the winning staging, which may have been committed by another silo.
    /// </summary>
    /// <param name="reason">What it is for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
    /// <param name="stagedAt">When the key was generated.</param>
    /// <param name="notBefore">The earliest staging time the caller will accept.</param>
    /// <param name="identitySerial">The installed identity revision the attempt is for, or null before enrollment.</param>
    /// <returns>The winning key and staging id, or null if there is no winner. The caller owns the key.</returns>
    /// <exception cref="InvalidFederationEnrollment">The winning staging cannot be read or is for another operation.</exception>
    Task<(ECDsa Key, string StagingId)?> StagePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial);

    /// <summary>
    /// Clear the pending key pair of an installed identity that cannot be unwrapped, unless it can still be used for the operation. Without this, a key staged
    /// before the key-encryption key was lost would hold back a new enrollment until it is outdated.
    /// </summary>
    /// <param name="reason">What the key is needed for, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
    /// <param name="identitySerial">The installed identity revision that cannot be unwrapped.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="FederationKeyEncryptionKeyUnavailable">There is no key-encryption key to unwrap the pending key with.</exception>
    Task DiscardUnusablePendingKey(string reason, string? identitySerial);

    /// <summary>
    /// Stop reusing the pending key pair if its staging id still matches.
    /// </summary>
    /// <param name="stagingId">The staging to clear.</param>
    /// <returns>Awaitable task.</returns>
    Task ClearPendingKey(string stagingId);

    /// <summary>
    /// Store a new identity if its staging still matches. It takes effect without a restart and clears the staging.
    /// </summary>
    /// <param name="key">The private key of the certificate.</param>
    /// <param name="certificate">The issued certificate.</param>
    /// <param name="authority">The authority certificate.</param>
    /// <param name="endpoint">The public endpoint of the authority.</param>
    /// <param name="reason">Why it is stored, see <see cref="FederationIssuanceReasons"/>.</param>
    /// <param name="stagingId">The staging used for this certificate, or null for a legacy install.</param>
    /// <param name="enrollmentId">The id of the enrollment whose code the certificate was obtained with, carried through renewals, or null when not known.</param>
    /// <returns>Awaitable task.</returns>
    Task Install(ECDsa key, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason, string? stagingId = null, string? enrollmentId = null);
}
