// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The exception that is thrown when this kernel holds an installed federation identity whose private key cannot be unwrapped with the key-encryption key it has.
/// </summary>
/// <remarks>
/// This is not the same as not being enrolled. It is not thrown when the key-encryption key itself is unavailable, see <see cref="FederationKeyEncryptionKeyUnavailable"/>.
/// </remarks>
/// <param name="serial">The serial number of the installed certificate.</param>
/// <param name="enrollmentId">The id of the enrollment the certificate was obtained with, or null when not known.</param>
public class FederationIdentityUnreadable(string serial, string? enrollmentId)
    : Exception("The installed federation identity cannot be unwrapped with the current key-encryption key. Restore that key, or enroll again with a new enrollment code.")
{
    /// <summary>
    /// Gets the serial number of the installed certificate.
    /// </summary>
    public string Serial { get; } = serial;

    /// <summary>
    /// Gets the id of the enrollment the certificate was obtained with, or null when not known.
    /// </summary>
    public string? EnrollmentId { get; } = enrollmentId;
}
