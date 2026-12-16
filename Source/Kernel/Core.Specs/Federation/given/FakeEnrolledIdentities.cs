// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// An <see cref="IFederationEnrolledIdentities"/> that keeps the identity in memory.
/// </summary>
public class FakeEnrolledIdentities : IFederationEnrolledIdentities
{
    FederationEnrolledIdentity? _identity;
    ECParameters? _pendingKey;

    /// <summary>
    /// Gets the reasons the identity was installed, in order.
    /// </summary>
    public List<string> Reasons { get; } = [];

    /// <summary>
    /// Gets the reason and time of the pending key, when there is one.
    /// </summary>
    public (string Reason, DateTimeOffset StagedAt)? Pending { get; private set; }

    /// <summary>
    /// Gets the number of keys that were staged.
    /// </summary>
    public int Staged { get; private set; }

    /// <inheritdoc/>
    public Task<ECDsa?> GetPendingKey(string reason, DateTimeOffset notBefore)
    {
        if (Pending is not { } pending || pending.Reason != reason || pending.StagedAt < notBefore)
        {
            Pending = null;
            _pendingKey = null;
            return Task.FromResult<ECDsa?>(null);
        }

        return Task.FromResult<ECDsa?>(ECDsa.Create(_pendingKey!.Value));
    }

    /// <inheritdoc/>
    public Task StagePendingKey(ECDsa key, string reason, DateTimeOffset stagedAt)
    {
        _pendingKey = key.ExportParameters(true);
        Pending = (reason, stagedAt);
        Staged++;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task ClearPendingKey()
    {
        Pending = null;
        _pendingKey = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<FederationEnrolledIdentity?> Get() => Task.FromResult(_identity);

    /// <inheritdoc/>
    public Task Install(ECDsa key, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason)
    {
        var withKey = certificate.CopyWithPrivateKey(ECDsa.Create(key.ExportParameters(true)));
        _identity = new(
            withKey,
            X509CertificateLoader.LoadCertificate(authority.RawData),
            FederationCertificateAuthority.GetIdentity(certificate) ?? string.Empty,
            certificate.SerialNumber,
            new DateTimeOffset(certificate.NotBefore),
            new DateTimeOffset(certificate.NotAfter),
            endpoint,
            FederationCertificateAuthority.Fingerprint(authority));
        Reasons.Add(reason);
        Pending = null;
        _pendingKey = null;
        return Task.CompletedTask;
    }
}
