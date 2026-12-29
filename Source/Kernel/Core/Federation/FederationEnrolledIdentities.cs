// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationEnrolledIdentities"/> that records the identity in the system event log
/// with its private key wrapped by the key-encryption key, bound to the identity and the serial number of its certificate.
/// </summary>
/// <param name="registry">The <see cref="IFederationCertificateRegistry"/> holding the recorded identity.</param>
/// <param name="protection">The <see cref="IFederationKeyProtection"/> that wraps the private key.</param>
/// <param name="logger">The logger.</param>
[Singleton]
public sealed partial class FederationEnrolledIdentities(
    IFederationCertificateRegistry registry,
    IFederationKeyProtection protection,
    ILogger<FederationEnrolledIdentities>? logger = null) : IFederationEnrolledIdentities, IDisposable
{
    const string Slot = "identity";
    const string Purpose = "identity";
    const string PendingPurpose = "pending-identity";
    const string PendingSlot = "pending-identity";
    const string PendingKeyUnavailable = "the pending key is not available for this attempt; retry later";

    readonly SemaphoreSlim _lock = new(1, 1);
    FederationEnrolledIdentity? _cached;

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

            ECDsa key;
            try
            {
#pragma warning disable CA2000 // The key is owned by the certificate it is attached to, which outlives this call.
                key = await Unwrap(installed.ProtectedPrivateKey, Purpose, installed.Identity, installed.Serial);
#pragma warning restore CA2000
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                // A key-encryption key that is unavailable is let through as it is: that can pass, and never means the identity is lost.
                throw new FederationIdentityUnreadable(installed.Serial, installed.EnrollmentId);
            }

            using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(installed.Certificate));
            _cached = new(
                certificate.CopyWithPrivateKey(key),
                X509CertificateLoader.LoadCertificate(Convert.FromBase64String(installed.Authority)),
                installed.Identity,
                installed.Serial,
                installed.NotBefore,
                installed.NotAfter,
                installed.Endpoint,
                installed.AuthorityFingerprint,
                installed.EnrollmentId);
            return _cached;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<(ECDsa Key, string StagingId)?> GetPendingKey(string reason, DateTimeOffset notBefore, string? identitySerial)
    {
        var pending = await registry.GetPendingKey();
        if (pending is null || pending.IdentitySerial != identitySerial)
        {
            return null;
        }

        if (pending.StagedAt < notBefore)
        {
            await ClearPendingKey(pending.StagingId);
            return null;
        }

        return await ReadPendingKey(pending, reason);
    }

    /// <inheritdoc/>
    public async Task<(ECDsa Key, string StagingId)?> StagePendingKey(string reason, DateTimeOffset stagedAt, DateTimeOffset notBefore, string? identitySerial)
    {
        var stagingId = Guid.NewGuid().ToString("N");
        using (var candidate = ECDsa.Create(ECCurve.NamedCurves.nistP256))
        {
            var pkcs8 = candidate.ExportPkcs8PrivateKey();
            try
            {
                var wrapped = await protection.Protect(pkcs8, $"{PendingPurpose}:{reason}", stagingId, identitySerial ?? string.Empty);
                await registry.Append(PendingSlot, new FederationPendingKeyStaged(reason, stagedAt, stagingId, Convert.ToBase64String(wrapped), identitySerial));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pkcs8);
            }
        }

        // Always use the fold's winner. A caller which lost the race must not clear a valid staging for a different operation.
        var winner = await registry.GetPendingKey();
        return winner is not null && winner.IdentitySerial == identitySerial && winner.StagedAt >= notBefore
            ? await ReadPendingKey(winner, reason)
            : null;
    }

    /// <inheritdoc/>
    public async Task DiscardUnusablePendingKey(string reason, string? identitySerial)
    {
        var pending = await registry.GetPendingKey();
        if (pending is null || pending.IdentitySerial != identitySerial)
        {
            return;
        }

        if (pending.Reason == reason)
        {
            try
            {
                using var key = await UnwrapPending(pending);
                return;
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                PendingKeyDiscarded(logger ?? NullLogger<FederationEnrolledIdentities>.Instance);
            }
        }

        await ClearPendingKey(pending.StagingId);
    }

    /// <inheritdoc/>
    public Task ClearPendingKey(string stagingId) => registry.Append(PendingSlot, new FederationPendingKeyCleared(stagingId));

    /// <inheritdoc/>
    public async Task Install(ECDsa key, X509Certificate2 certificate, X509Certificate2 authority, string endpoint, string reason, string? stagingId = null, string? enrollmentId = null)
    {
        var pkcs8 = key.ExportPkcs8PrivateKey();
        try
        {
            var identity = FederationCertificateAuthority.GetIdentity(certificate) ?? string.Empty;
            var wrapped = await protection.Protect(pkcs8, Purpose, identity, certificate.SerialNumber);
            await registry.Append(Slot, new FederationIdentityInstalled(
                identity,
                certificate.SerialNumber,
                new DateTimeOffset(certificate.NotBefore),
                new DateTimeOffset(certificate.NotAfter),
                endpoint,
                FederationCertificateAuthority.Fingerprint(authority),
                Convert.ToBase64String(authority.RawData),
                Convert.ToBase64String(certificate.RawData),
                Convert.ToBase64String(wrapped),
                reason,
                stagingId,
                enrollmentId));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs8);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Deferring the federation attempt because the pending key could not be unwrapped on this silo")]
    static partial void PendingKeyUnwrapFailed(ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Deferring the federation attempt because the pending key is for a different operation")]
    static partial void PendingKeyForDifferentOperation(ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Discarding a pending federation key that cannot be unwrapped, because the identity it was staged for cannot be unwrapped either")]
    static partial void PendingKeyDiscarded(ILogger logger);

    async Task<(ECDsa Key, string StagingId)> ReadPendingKey(FederationPendingKeyStaged pending, string reason)
    {
        if (pending.Reason != reason)
        {
            PendingKeyForDifferentOperation(logger ?? NullLogger<FederationEnrolledIdentities>.Instance);
            throw new InvalidFederationEnrollment(PendingKeyUnavailable);
        }

        try
        {
            return (await UnwrapPending(pending), pending.StagingId);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or FederationKeyEncryptionKeyUnavailable)
        {
            PendingKeyUnwrapFailed(logger ?? NullLogger<FederationEnrolledIdentities>.Instance);
            throw new InvalidFederationEnrollment(PendingKeyUnavailable);
        }
    }

    Task<ECDsa> UnwrapPending(FederationPendingKeyStaged pending) =>
        Unwrap(pending.ProtectedPrivateKey, $"{PendingPurpose}:{pending.Reason}", pending.StagingId, pending.IdentitySerial ?? string.Empty);

    async Task<ECDsa> Unwrap(string protectedPrivateKey, string purpose, string identity, string serial)
    {
        var pkcs8 = await protection.Unprotect(Convert.FromBase64String(protectedPrivateKey), purpose, identity, serial);
        try
        {
            var key = ECDsa.Create();
            try
            {
                key.ImportPkcs8PrivateKey(pkcs8, out _);
                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs8);
        }
    }
}
