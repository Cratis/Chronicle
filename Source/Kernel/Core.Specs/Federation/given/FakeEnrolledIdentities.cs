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
    string? _stagingId;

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
    public Task<FederationPendingKeyLease?> LeasePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial)
    {
        if (Pending is not { } pending || pending.Reason != reason || pending.StagedAt < notBefore)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            _pendingKey = key.ExportParameters(true);
            _stagingId = Guid.NewGuid().ToString("N");
            Pending = (reason, stagedAt);
            Staged++;
        }

        return Task.FromResult<FederationPendingKeyLease?>(CreateLease(stagedAt));
    }

    /// <inheritdoc/>
    public Task CompletePendingKey(FederationPendingKeyLease lease, bool discard)
    {
        if (discard && lease.StagingId == _stagingId)
        {
            Pending = null;
            _pendingKey = null;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<FederationEnrolledIdentity?> Get() => Task.FromResult(_identity);

    /// <inheritdoc/>
    public Task<bool> Install(FederationPendingKeyLease lease, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason)
    {
        var withKey = certificate.CopyWithPrivateKey(lease.Key);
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
        return Task.FromResult(true);
    }

    FederationPendingKeyLease CreateLease(DateTimeOffset stagedAt)
    {
        var operationId = Guid.NewGuid().ToString("N");
        var leaseUntil = stagedAt + FederationPendingKeys.LeaseDuration;
        ECDsa? leasedKey = null;
        try
        {
            leasedKey = ECDsa.Create(_pendingKey!.Value);
            var lease = new FederationPendingKeyLease(leasedKey, _stagingId!, operationId, leaseUntil);
            leasedKey = null;
            return lease;
        }
        finally
        {
            leasedKey?.Dispose();
        }
    }
}
