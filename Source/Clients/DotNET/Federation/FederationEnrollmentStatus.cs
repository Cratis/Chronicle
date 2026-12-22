// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The state of a kernel as a peer of a hosted federation authority. Neither key material nor the enrollment code is part of it.
/// </summary>
/// <param name="Enrolled">Whether the kernel holds a certificate from an authority.</param>
/// <param name="Identity">The identity in the certificate. Empty when not enrolled.</param>
/// <param name="Serial">The serial number of the certificate. Empty when not enrolled.</param>
/// <param name="NotAfter">When the certificate expires, or null when not enrolled.</param>
/// <param name="RenewAfter">When the certificate becomes due for renewal, or null when not enrolled.</param>
/// <param name="Endpoint">The public endpoint of the authority. Empty when not enrolled.</param>
/// <param name="AuthorityFingerprint">The SHA-256 fingerprint of the authority root, as lowercase hex. Empty when not enrolled.</param>
/// <param name="Expired">Whether the certificate has expired, so the kernel is locked out until it is enrolled again.</param>
/// <param name="Connected">Whether this kernel exchanges with the authority in at least one direction. It becomes true after a successful exchange and stays true when one direction is refused while the other still works. False when not enrolled, when the certificate has expired, before the first successful exchange, and after the session is lost or fails.</param>
/// <param name="LastExchange">When the authority last answered a pull of this kernel, when an inbound batch was last delivered to the authority, or when a certificate renewal last succeeded, whichever is latest. Null when none has happened since the kernel started.</param>
/// <param name="LastError">The last failure of the session, scrubbed of secrets. A successful exchange clears it only when neither direction remains denied. Empty when there is none.</param>
/// <param name="Denied">Whether the authority refused at least one direction (pull or serve) of this kernel's link without a later successful exchange in that direction.</param>
/// <remarks>
/// The full constructor is marked for JSON because the record also keeps the constructors of earlier releases for binary compatibility,
/// and a serializer offered several public constructors refuses rather than guesses.
/// </remarks>
[method: JsonConstructor]
public record FederationEnrollmentStatus(
    bool Enrolled,
    string Identity,
    string Serial,
    DateTimeOffset? NotAfter,
    DateTimeOffset? RenewAfter,
    string Endpoint,
    string AuthorityFingerprint,
    bool Expired,
    bool Connected = false,
    DateTimeOffset? LastExchange = null,
    string LastError = "",
    bool Denied = false)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FederationEnrollmentStatus"/> class with the shape published before the session state and the denial were added.
    /// Kept so assemblies compiled against that client keep binding to it.
    /// </summary>
    /// <param name="enrolled">Whether the kernel holds a certificate from an authority.</param>
    /// <param name="identity">The identity in the certificate.</param>
    /// <param name="serial">The serial number of the certificate.</param>
    /// <param name="notAfter">When the certificate expires.</param>
    /// <param name="renewAfter">When the certificate becomes due for renewal.</param>
    /// <param name="endpoint">The public endpoint of the authority.</param>
    /// <param name="authorityFingerprint">The SHA-256 fingerprint of the authority root.</param>
    /// <param name="expired">Whether the certificate has expired.</param>
    public FederationEnrollmentStatus(
        bool enrolled,
        string identity,
        string serial,
        DateTimeOffset? notAfter,
        DateTimeOffset? renewAfter,
        string endpoint,
        string authorityFingerprint,
        bool expired)
        : this(enrolled, identity, serial, notAfter, renewAfter, endpoint, authorityFingerprint, expired, false, null, string.Empty, false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FederationEnrollmentStatus"/> class with the shape published before the denial was added.
    /// Kept so assemblies compiled against that client keep binding to it.
    /// </summary>
    /// <param name="enrolled">Whether the kernel holds a certificate from an authority.</param>
    /// <param name="identity">The identity in the certificate.</param>
    /// <param name="serial">The serial number of the certificate.</param>
    /// <param name="notAfter">When the certificate expires.</param>
    /// <param name="renewAfter">When the certificate becomes due for renewal.</param>
    /// <param name="endpoint">The public endpoint of the authority.</param>
    /// <param name="authorityFingerprint">The SHA-256 fingerprint of the authority root.</param>
    /// <param name="expired">Whether the certificate has expired.</param>
    /// <param name="connected">Whether the session this kernel dialed to the authority is open.</param>
    /// <param name="lastExchange">When the last successful exchange with the authority happened.</param>
    /// <param name="lastError">The last failure of the session, scrubbed of secrets.</param>
    public FederationEnrollmentStatus(
        bool enrolled,
        string identity,
        string serial,
        DateTimeOffset? notAfter,
        DateTimeOffset? renewAfter,
        string endpoint,
        string authorityFingerprint,
        bool expired,
        bool connected,
        DateTimeOffset? lastExchange,
        string lastError)
        : this(enrolled, identity, serial, notAfter, renewAfter, endpoint, authorityFingerprint, expired, connected, lastExchange, lastError, false)
    {
    }

#pragma warning disable SA1313 // Preserve released deconstruction parameter names for named positional patterns.
    /// <summary>
    /// Deconstructs the status into the shape published before the session state and the denial were added.
    /// The parameter names match the ones the compiler generated for that shape, so named positional patterns keep compiling.
    /// </summary>
    /// <param name="Enrolled">Whether the kernel holds a certificate from an authority.</param>
    /// <param name="Identity">The identity in the certificate.</param>
    /// <param name="Serial">The serial number of the certificate.</param>
    /// <param name="NotAfter">When the certificate expires.</param>
    /// <param name="RenewAfter">When the certificate becomes due for renewal.</param>
    /// <param name="Endpoint">The public endpoint of the authority.</param>
    /// <param name="AuthorityFingerprint">The SHA-256 fingerprint of the authority root.</param>
    /// <param name="Expired">Whether the certificate has expired.</param>
    public void Deconstruct(
        out bool Enrolled,
        out string Identity,
        out string Serial,
        out DateTimeOffset? NotAfter,
        out DateTimeOffset? RenewAfter,
        out string Endpoint,
        out string AuthorityFingerprint,
        out bool Expired)
    {
        Enrolled = this.Enrolled;
        Identity = this.Identity;
        Serial = this.Serial;
        NotAfter = this.NotAfter;
        RenewAfter = this.RenewAfter;
        Endpoint = this.Endpoint;
        AuthorityFingerprint = this.AuthorityFingerprint;
        Expired = this.Expired;
    }

    /// <summary>
    /// Deconstructs the status into the shape published before the denial was added.
    /// The parameter names match the ones the compiler generated for that shape, so named positional patterns keep compiling.
    /// </summary>
    /// <param name="Enrolled">Whether the kernel holds a certificate from an authority.</param>
    /// <param name="Identity">The identity in the certificate.</param>
    /// <param name="Serial">The serial number of the certificate.</param>
    /// <param name="NotAfter">When the certificate expires.</param>
    /// <param name="RenewAfter">When the certificate becomes due for renewal.</param>
    /// <param name="Endpoint">The public endpoint of the authority.</param>
    /// <param name="AuthorityFingerprint">The SHA-256 fingerprint of the authority root.</param>
    /// <param name="Expired">Whether the certificate has expired.</param>
    /// <param name="Connected">Whether the session this kernel dialed to the authority is open.</param>
    /// <param name="LastExchange">When the last successful exchange with the authority happened.</param>
    /// <param name="LastError">The last failure of the session, scrubbed of secrets.</param>
    public void Deconstruct(
        out bool Enrolled,
        out string Identity,
        out string Serial,
        out DateTimeOffset? NotAfter,
        out DateTimeOffset? RenewAfter,
        out string Endpoint,
        out string AuthorityFingerprint,
        out bool Expired,
        out bool Connected,
        out DateTimeOffset? LastExchange,
        out string LastError)
    {
        Deconstruct(out Enrolled, out Identity, out Serial, out NotAfter, out RenewAfter, out Endpoint, out AuthorityFingerprint, out Expired);
        Connected = this.Connected;
        LastExchange = this.LastExchange;
        LastError = this.LastError;
    }
#pragma warning restore SA1313
}
