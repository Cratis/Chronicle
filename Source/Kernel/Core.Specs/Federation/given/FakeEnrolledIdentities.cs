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
    /// Makes the identity one that was installed before the enrollment was recorded.
    /// </summary>
    public void ForgetTheEnrollment() => _identity = _identity! with { EnrollmentId = null };

    /// <summary>
    /// Gets the reason and time of the pending key, when there is one.
    /// </summary>
    public (string Reason, DateTimeOffset StagedAt)? Pending { get; private set; }

    /// <summary>
    /// Gets the number of keys that were staged.
    /// </summary>
    public int Staged { get; private set; }

    /// <inheritdoc/>
    public async Task<(ECDsa Key, string StagingId)?> GetPendingKey(string reason, DateTimeOffset notBefore, string? identitySerial)
    {
        if (Pending is not { } pending || _identity?.Serial != identitySerial)
        {
            return null;
        }

        if (pending.StagedAt < notBefore)
        {
            await ClearPendingKey(_stagingId!);
            return null;
        }

        if (pending.Reason != reason)
        {
            throw new InvalidFederationEnrollment("the pending key is for a different operation");
        }

        return (ECDsa.Create(_pendingKey!.Value), _stagingId!);
    }

    /// <inheritdoc/>
    public async Task<(ECDsa Key, string StagingId)?> StagePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _pendingKey = key.ExportParameters(true);
        _stagingId = Guid.NewGuid().ToString("N");
        Pending = (reason, stagedAt);
        Staged++;
        return await GetPendingKey(reason, notBefore, identitySerial);
    }

    /// <inheritdoc/>
    public Task DiscardUnusablePendingKey(string reason, string? identitySerial) =>
        Pending is { } pending && pending.Reason != reason && _identity?.Serial == identitySerial ? ClearPendingKey(_stagingId!) : Task.CompletedTask;

    /// <inheritdoc/>
    public Task ClearPendingKey(string stagingId)
    {
        if (_stagingId == stagingId)
        {
            Pending = null;
            _pendingKey = null;
            _stagingId = null;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<FederationEnrolledIdentity?> Get() => Task.FromResult(_identity);

    /// <inheritdoc/>
    public Task Install(ECDsa key, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason, string? stagingId = null, string? enrollmentId = null)
    {
        if (stagingId is not null && stagingId != _stagingId)
        {
            return Task.CompletedTask;
        }

        var withKey = certificate.CopyWithPrivateKey(ECDsa.Create(key.ExportParameters(true)));
        _identity = new(
            withKey,
            X509CertificateLoader.LoadCertificate(authority.RawData),
            FederationCertificateAuthority.GetIdentity(certificate) ?? string.Empty,
            certificate.SerialNumber,
            new DateTimeOffset(certificate.NotBefore),
            new DateTimeOffset(certificate.NotAfter),
            endpoint,
            FederationCertificateAuthority.Fingerprint(authority),
            enrollmentId);
        Reasons.Add(reason);
        return ClearPendingKey(_stagingId!);
    }
}
