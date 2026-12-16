// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// This kernel was enrolled, or renewed its certificate. The event source id is the identity slot. The private key is only ever recorded wrapped by the operator's key-encryption key, bound to the identity and serial.
/// </summary>
/// <param name="Identity">The identity in the certificate.</param>
/// <param name="Serial">The serial number of the certificate.</param>
/// <param name="NotBefore">When the certificate becomes valid.</param>
/// <param name="NotAfter">When the certificate expires.</param>
/// <param name="Endpoint">The public endpoint of the authority.</param>
/// <param name="AuthorityFingerprint">The SHA-256 fingerprint of the authority certificate, as lowercase hex.</param>
/// <param name="Authority">The authority certificate, DER encoded and base64.</param>
/// <param name="Certificate">The issued certificate, DER encoded and base64.</param>
/// <param name="ProtectedPrivateKey">The private key, wrapped by the key-encryption key with the identity and serial as associated data, base64.</param>
/// <param name="Reason">Why it was installed, <c language="text">enrollment</c> or <c language="text">renewal</c>.</param>
[EventType]
[GenerateSerializer, Alias("Cratis.Chronicle.Federation.FederationIdentityInstalled")]
public record FederationIdentityInstalled(
    [property: Id(0)] string Identity,
    [property: Id(1)] string Serial,
    [property: Id(2)] DateTimeOffset NotBefore,
    [property: Id(3)] DateTimeOffset NotAfter,
    [property: Id(4)] string Endpoint,
    [property: Id(5)] string AuthorityFingerprint,
    [property: Id(6)] string Authority,
    [property: Id(7)] string Certificate,
    [property: Id(8)] string ProtectedPrivateKey,
    [property: Id(9)] string Reason)
{
    /// <inheritdoc/>
    public override string ToString() => nameof(FederationIdentityInstalled);
}
