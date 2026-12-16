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
            var current = await identities.Get();
            if (current is not null && current.AuthorityFingerprint == parsed.AuthorityFingerprint && current.NotAfter > now)
            {
                return new(current.Identity, current.Serial, current.NotAfter, current.Endpoint, true);
            }

            var endpoint = new Uri(parsed.Endpoint);
            using var authority = await transport.GetAuthority(endpoint, parsed.AuthorityFingerprint, cancellationToken)
                ?? throw new InvalidFederationEnrollment("the authority could not be reached, or it does not present the certificate the enrollment code names");

            using var lease = await identities.LeasePendingKey(FederationIssuanceReasons.Enrollment, now, now - _pendingGrace, current?.Serial)
                ?? throw new InvalidFederationEnrollment("the installed identity or pending key changed while staging a key; retry the operation");

            var installed = await UseLease(
                lease,
                ct => transport.Redeem(endpoint, authority, new(parsed.EnrollmentId, parsed.Secret, CreateSigningRequest(lease.Key)), ct),
                issuance => AcceptRedemption(parsed, lease, issuance),
                cancellationToken) ?? throw new InvalidFederationEnrollment("the installed identity or pending key changed while staging a key; retry the operation");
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

            using var lease = await identities.LeasePendingKey(FederationIssuanceReasons.Renewal, now, now - _pendingGrace, current.Serial);
            if (lease is null)
            {
                return false;
            }

            var installed = await UseLease(
                lease,
                ct => transport.Renew(new Uri(current.Endpoint), current.Authority, current.Certificate, new(CreateSigningRequest(lease.Key)), ct),
                issuance => AcceptRenewal(current, lease, issuance),
                cancellationToken);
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

    static string CreateSigningRequest(ECDsa key) =>
        Convert.ToBase64String(new CertificateRequest("CN=chronicle-federation-peer", key, HashAlgorithmName.SHA256).CreateSigningRequest());

    async Task<FederationEnrolledIdentity?> UseLease(
        FederationPendingKeyLease lease,
        Func<CancellationToken, Task<FederationIssuance>> request,
        Func<FederationIssuance, Task<FederationEnrolledIdentity?>> accept,
        CancellationToken cancellationToken)
    {
        var discard = false;
        using var deadline = LeaseDeadline(lease);
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
            linked.Token.ThrowIfCancellationRequested();
            var issuance = await request(linked.Token);
            discard = issuance.Outcome != FederationIssuanceOutcome.Unanswered;
            return await accept(issuance);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            await identities.CompletePendingKey(lease, discard);
        }
    }

    Task<FederationEnrolledIdentity?> AcceptRedemption(FederationEnrollmentCode parsed, FederationPendingKeyLease lease, FederationIssuance issuance)
    {
        if (issuance.Outcome != FederationIssuanceOutcome.Issued)
        {
            logger.EnrollmentWasRefused(parsed.EnrollmentId);
            throw new InvalidFederationEnrollment("the authority did not accept the enrollment code. It may be unknown, expired or already used");
        }

        return Install(lease, issuance, parsed.AuthorityFingerprint, parsed.Endpoint, FederationIssuanceReasons.Enrollment);
    }

    Task<FederationEnrolledIdentity?> AcceptRenewal(FederationEnrolledIdentity current, FederationPendingKeyLease lease, FederationIssuance issuance)
    {
        if (issuance.Outcome != FederationIssuanceOutcome.Issued)
        {
            logger.RenewalWasRefused(current.Identity);
            return Task.FromResult<FederationEnrolledIdentity?>(null);
        }

        var endpoint = Uri.TryCreate(issuance.Endpoint, UriKind.Absolute, out var moved) && moved.Scheme == Uri.UriSchemeHttps
            ? moved.ToString()
            : current.Endpoint;
        return Install(lease, issuance, current.AuthorityFingerprint, endpoint, FederationIssuanceReasons.Renewal, current.Identity);
    }

    CancellationTokenSource LeaseDeadline(FederationPendingKeyLease lease)
    {
        var remaining = lease.LeaseUntil - timeProvider.GetUtcNow();
        if (remaining > TimeSpan.Zero)
        {
            return new(remaining, timeProvider);
        }

        var elapsed = new CancellationTokenSource();
        elapsed.Cancel();
        return elapsed;
    }

    async Task<FederationEnrolledIdentity?> Install(
        FederationPendingKeyLease lease,
        FederationIssuance issuance,
        string authorityFingerprint,
        string endpoint,
        string reason,
        string? expectedIdentity = null)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(issuance.Certificate));
        using var authority = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(issuance.Authority));

        if (FederationCertificateAuthority.Fingerprint(authority) != authorityFingerprint)
        {
            throw new InvalidFederationEnrollment("the authority certificate does not match the fingerprint the enrollment code carries");
        }

        if (!FederationCertificateAuthority.ChainsTo(certificate, authority, timeProvider.GetUtcNow(), FederationCertificateAuthority.ClientAuthentication))
        {
            throw new InvalidFederationEnrollment("the issued certificate does not chain to the authority");
        }

        using var certificateKey = certificate.GetECDsaPublicKey();
        if (certificateKey?.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(lease.Key.ExportSubjectPublicKeyInfo()) != true)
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

        return await identities.Install(lease, certificate, authority, endpoint, reason) ? await identities.Get() : null;
    }
}
