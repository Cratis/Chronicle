// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationPeerEnrollment"/>.
/// </summary>
/// <remarks>
/// The key pair is generated here and the private key never leaves this kernel. The identity of the issued certificate is
/// decided by the authority from the enrollment, so the certificate request only proves possession of the key.
/// </remarks>
/// <param name="identities">The <see cref="IFederationEnrolledIdentities"/> holding this kernel's identity.</param>
/// <param name="transport">The <see cref="IFederationEnrollmentTransport"/> reaching the authority.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
/// <param name="logger">The logger.</param>
/// <param name="status">The optional <see cref="IFederationStatus"/> a successful renewal is recorded in.</param>
[Singleton]
public sealed class FederationPeerEnrollment(
    IFederationEnrolledIdentities identities,
    IFederationEnrollmentTransport transport,
    TimeProvider timeProvider,
    ILogger<FederationPeerEnrollment> logger,
    IFederationStatus? status = null) : IFederationPeerEnrollment, IDisposable
{
    /// <summary>
    /// How long a pending key pair is reused for a retry. It matches the grace an authority allows by default. An authority configured
    /// with a shorter one refuses the retry, which clears the key.
    /// </summary>
    static readonly TimeSpan _pendingGrace = new FederationHostedOptions().EnrollmentLifetime;

    readonly SemaphoreSlim _lock = new(1, 1);

    /// <inheritdoc/>
    public void Dispose() => _lock.Dispose();

    /// <inheritdoc/>
    public async Task<FederationRedemption> Redeem(string code, CancellationToken cancellationToken = default)
    {
        if (!FederationEnrollmentCode.TryParse(code, out var parsed))
        {
            throw new InvalidFederationEnrollment("the enrollment code is not valid");
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var now = timeProvider.GetUtcNow();
            FederationEnrolledIdentity? current = null;
            FederationIdentityUnreadable? unreadable = null;
            try
            {
                current = await identities.Get();
            }
            catch (FederationIdentityUnreadable ex) when (ex.EnrollmentId != parsed.EnrollmentId)
            {
                // Only the code of another enrollment can replace an identity that cannot be unwrapped. The code it came from is spent.
                unreadable = ex;
            }

            var holdsOne = current is not null && current.AuthorityFingerprint == parsed.AuthorityFingerprint && current.NotAfter > now;
            if (holdsOne && current!.EnrollmentId == parsed.EnrollmentId)
            {
                return new(current.Identity, current.Serial, current.NotAfter, current.Endpoint, true);
            }

            // The authority is found and verified before any key is staged, so an unreachable or wrongly pinned authority leaves no pending key behind.
            var endpoint = new Uri(parsed.Endpoint);
            using var authority = await transport.GetAuthority(endpoint, parsed.AuthorityFingerprint, cancellationToken)
                ?? throw new InvalidFederationEnrollment("the authority could not be reached, or it does not present the certificate the enrollment code names");

            if (unreadable is not null)
            {
                await identities.DiscardUnusablePendingKey(FederationIssuanceReasons.Enrollment, unreadable.Serial);
            }

            // The key is kept until the authority has answered: a response that is lost on its way back leaves this kernel able to ask again with the
            // same certificate request, which the authority answers for as long as the grace allows.
            var pending = await GetOrCreateKey(FederationIssuanceReasons.Enrollment, now, current?.Serial ?? unreadable?.Serial)
                ?? throw new InvalidFederationEnrollment("the pending enrollment changed; retry with the current identity");
            using var key = pending.Key;
            var csr = new CertificateRequest("CN=chronicle-federation-peer", key, HashAlgorithmName.SHA256).CreateSigningRequest();

            var issuance = await transport.Redeem(
                endpoint,
                authority,
                new(parsed.EnrollmentId, parsed.Secret, Convert.ToBase64String(csr)),
                cancellationToken);

            if (issuance.Outcome != FederationIssuanceOutcome.Issued)
            {
                if (issuance.Outcome != FederationIssuanceOutcome.Unanswered)
                {
                    // Only an answer ends the attempt. No answer may be a response that was lost on its way back, which the same key can still ask for again.
                    await identities.ClearPendingKey(pending.StagingId);
                }

                logger.EnrollmentWasRefused(parsed.EnrollmentId);
                if (holdsOne && current!.EnrollmentId is null)
                {
                    // An identity from before the enrollment was recorded cannot tell whether this code is the one it came from, so a code the
                    // authority no longer accepts, such as the one used for it, keeps it as it was.
                    return new(current.Identity, current.Serial, current.NotAfter, current.Endpoint, true);
                }

                throw new InvalidFederationEnrollment("the authority did not accept the enrollment code. It may be unknown, expired or already used");
            }

            var installed = await Install(key, pending.StagingId, issuance, parsed.AuthorityFingerprint, parsed.Endpoint, FederationIssuanceReasons.Enrollment, now, null, parsed.EnrollmentId)
                ?? throw new InvalidFederationEnrollment("the pending key is no longer current; the certificate was not installed");
            if (unreadable is not null)
            {
                logger.ReplacedUnreadableIdentity(unreadable.Serial, unreadable.EnrollmentId, parsed.EnrollmentId);
            }

            logger.Enrolled(installed.Identity, installed.Serial, installed.NotAfter);
            return new(installed.Identity, installed.Serial, installed.NotAfter, installed.Endpoint, false);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<bool> RenewIfDue(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var current = await identities.Get();
            var now = timeProvider.GetUtcNow();
            if (current is null || now < current.NotBefore + ((current.NotAfter - current.NotBefore) / 2))
            {
                return false;
            }

            (ECDsa Key, string StagingId)? pendingKey;
            try
            {
                pendingKey = await GetOrCreateKey(FederationIssuanceReasons.Renewal, now, current.Serial);
            }
            catch (InvalidFederationEnrollment)
            {
                return false;
            }

            if (pendingKey is not { } pending)
            {
                return false;
            }

            using var key = pending.Key;
            var csr = new CertificateRequest("CN=chronicle-federation-peer", key, HashAlgorithmName.SHA256).CreateSigningRequest();

            var issuance = await transport.Renew(
                new Uri(current.Endpoint),
                current.Authority,
                current.Certificate,
                new(Convert.ToBase64String(csr)),
                cancellationToken);

            if (issuance.Outcome != FederationIssuanceOutcome.Issued)
            {
                if (issuance.Outcome != FederationIssuanceOutcome.Unanswered)
                {
                    await identities.ClearPendingKey(pending.StagingId);
                }

                logger.RenewalWasRefused(current.Identity);
                return false;
            }

            var endpoint = Uri.TryCreate(issuance.Endpoint, UriKind.Absolute, out var moved) && moved.Scheme == Uri.UriSchemeHttps
                ? moved.ToString()
                : current.Endpoint;
            var installed = await Install(key, pending.StagingId, issuance, current.AuthorityFingerprint, endpoint, FederationIssuanceReasons.Renewal, now, current.Identity, current.EnrollmentId);
            if (installed is null)
            {
                return false;
            }

            logger.Renewed(installed.Identity, installed.Serial, installed.NotAfter);
            status?.RecordDialRenewed();
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    async Task<(ECDsa Key, string StagingId)?> GetOrCreateKey(string reason, DateTimeOffset now, string? identitySerial) =>
        await identities.GetPendingKey(reason, now - _pendingGrace, identitySerial)
        ?? await identities.StagePendingKey(reason, now, now - _pendingGrace, identitySerial);

    async Task<FederationEnrolledIdentity?> Install(ECDsa key, string stagingId, FederationIssuance issuance, string authorityFingerprint, string endpoint, string reason, DateTimeOffset now, string? expectedIdentity, string? enrollmentId)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(issuance.Certificate));
        using var authority = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(issuance.Authority));

        if (FederationCertificateAuthority.Fingerprint(authority) != authorityFingerprint)
        {
            throw new InvalidFederationEnrollment("the authority certificate does not match the fingerprint the enrollment code carries");
        }

        if (!FederationCertificateAuthority.ChainsTo(certificate, authority, now, FederationCertificateAuthority.ClientAuthentication))
        {
            throw new InvalidFederationEnrollment("the issued certificate does not chain to the authority");
        }

        using var certificateKey = certificate.GetECDsaPublicKey();
        if (certificateKey?.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(key.ExportSubjectPublicKeyInfo()) != true)
        {
            throw new InvalidFederationEnrollment("the issued certificate is not for the key this kernel generated");
        }

        var identity = FederationCertificateAuthority.GetIdentity(certificate);
        if (identity is null || identity != issuance.Identity)
        {
            throw new InvalidFederationEnrollment("the issued certificate does not carry the identity the authority reported");
        }

        if (expectedIdentity is not null && identity != expectedIdentity)
        {
            throw new InvalidFederationEnrollment("the renewed certificate carries a different identity");
        }

        if (issuance.Serial != certificate.SerialNumber)
        {
            throw new InvalidFederationEnrollment("the issued certificate does not match the serial the authority reported");
        }

        await identities.Install(key, certificate, authority, endpoint, reason, stagingId, enrollmentId);
        var installed = await identities.Get();
        return installed?.Serial == issuance.Serial ? installed : null;
    }
}
