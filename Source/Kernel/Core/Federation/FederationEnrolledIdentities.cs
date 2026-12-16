// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Storage.Security;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationEnrolledIdentities"/> that records the identity in the system event log
/// with its private key wrapped by the key-encryption key, bound to the identity and the serial number of its certificate.
/// </summary>
/// <param name="registry">The <see cref="IFederationCertificateRegistry"/> holding the recorded identity.</param>
/// <param name="protection">The <see cref="IFederationKeyProtection"/> that wraps the private key.</param>
/// <param name="grainFactory">The factory for accessing the shared pending key grain.</param>
[Singleton]
public sealed class FederationEnrolledIdentities(IFederationCertificateRegistry registry, IFederationKeyProtection protection, IGrainFactory grainFactory) : IFederationEnrolledIdentities, IDisposable
{
    const string Purpose = "identity";
    const string PendingPurpose = "pending-identity";

    readonly SemaphoreSlim _lock = new(1, 1);
    FederationEnrolledIdentity? _cached;

    IFederationPendingKeys PendingKeys => grainFactory.GetGrain<IFederationPendingKeys>(IFederationPendingKeys.Key);

    /// <inheritdoc/>
    public void Dispose() => _lock.Dispose();

    /// <inheritdoc/>
    public async Task<FederationEnrolledIdentity?> Get()
    {
        var installed = await registry.GetInstalledIdentity();
        if (installed is null)
        {
            return null;
        }

        await _lock.WaitAsync();
        try
        {
            if (_cached?.Serial == installed.Serial)
            {
                return _cached;
            }

            var pkcs8 = await protection.Unprotect(Convert.FromBase64String(installed.ProtectedPrivateKey), Purpose, installed.Identity, installed.Serial);
#pragma warning disable CA2000 // The key is owned by the certificate it is attached to, which outlives this call.
            var key = ECDsa.Create();
#pragma warning restore CA2000
            key.ImportPkcs8PrivateKey(pkcs8, out _);
            CryptographicOperations.ZeroMemory(pkcs8);

            using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(installed.Certificate));
            _cached = new(
                certificate.CopyWithPrivateKey(key),
                X509CertificateLoader.LoadCertificate(Convert.FromBase64String(installed.Authority)),
                installed.Identity,
                installed.Serial,
                installed.NotBefore,
                installed.NotAfter,
                installed.Endpoint,
                installed.AuthorityFingerprint);
            return _cached;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<FederationPendingKeyLease?> LeasePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial)
    {
        var operationId = Guid.NewGuid().ToString("N");
        var acquired = await PendingKeys.Acquire(reason, notBefore, identitySerial, operationId);
        if (acquired.Pending is not { } pending)
        {
            return acquired.CanStage ? await Stage(reason, stagedAt, identitySerial, operationId) : null;
        }

        try
        {
            return await Unwrap(pending);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            await PendingKeys.Complete(pending.StagingId, operationId, discard: true);
            return await Stage(reason, stagedAt, identitySerial, operationId);
        }
        catch
        {
            await PendingKeys.Complete(pending.StagingId, operationId, discard: false);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task CompletePendingKey(FederationPendingKeyLease lease, bool discard) =>
        PendingKeys.Complete(lease.StagingId, lease.OperationId, discard);

    /// <inheritdoc/>
    public async Task<bool> Install(FederationPendingKeyLease lease, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason)
    {
        var pkcs8 = lease.Key.ExportPkcs8PrivateKey();
        try
        {
            var identity = FederationCertificateAuthority.GetIdentity(certificate) ?? string.Empty;
            var wrapped = await protection.Protect(pkcs8, Purpose, identity, certificate.SerialNumber);
            return await PendingKeys.Install(lease.StagingId, lease.OperationId, new FederationIdentityInstalled(
                identity,
                certificate.SerialNumber,
                new DateTimeOffset(certificate.NotBefore),
                new DateTimeOffset(certificate.NotAfter),
                endpoint,
                FederationCertificateAuthority.Fingerprint(authority),
                Convert.ToBase64String(authority.RawData),
                Convert.ToBase64String(certificate.RawData),
                Convert.ToBase64String(wrapped),
                reason));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs8);
        }
    }

    async Task<FederationPendingKeyLease?> Stage(string reason, DateTimeOffset stagedAt, string? identitySerial, string operationId)
    {
        ECDsa? key = null;
        try
        {
            key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var pkcs8 = key.ExportPkcs8PrivateKey();
            FederationPendingKeyState? staged;
            try
            {
                var stagingId = Guid.NewGuid().ToString("N");
                var wrapped = await protection.Protect(pkcs8, PendingPurpose, reason, stagingId);
                var pending = new FederationPendingKeyState(reason, stagedAt, stagingId, Convert.ToBase64String(wrapped), identitySerial);
                staged = await PendingKeys.Stage(pending, operationId);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }

            if (staged is null)
            {
                return null;
            }

            var lease = new FederationPendingKeyLease(key, staged.StagingId, operationId, staged.LeaseUntil!.Value);
            key = null;
            return lease;
        }
        finally
        {
            key?.Dispose();
        }
    }

    async Task<FederationPendingKeyLease> Unwrap(FederationPendingKeyState pending)
    {
        var pkcs8 = await protection.Unprotect(Convert.FromBase64String(pending.ProtectedPrivateKey), PendingPurpose, pending.Reason, pending.StagingId);
        ECDsa? key = null;
        try
        {
            key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(pkcs8, out _);
            var lease = new FederationPendingKeyLease(key, pending.StagingId, pending.OperationId!, pending.LeaseUntil!.Value);
            key = null;
            return lease;
        }
        finally
        {
            key?.Dispose();
            CryptographicOperations.ZeroMemory(pkcs8);
        }
    }
}
