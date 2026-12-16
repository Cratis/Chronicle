// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationAuthority"/>.
/// </summary>
/// <remarks>
/// The grain is a single activation, so requests are decided one at a time cluster-wide. Every issuance and revocation is
/// appended to the system event log before the answer leaves the grain, so there is no certificate in the world that the
/// registry does not know about. The token secret and every private key stay out of events and logs.
/// </remarks>
/// <param name="registry">The <see cref="IFederationCertificateRegistry"/>.</param>
/// <param name="keys">The <see cref="IFederationAuthorityKeys"/>.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
/// <param name="logger">The logger.</param>
public class FederationAuthority(
    IFederationCertificateRegistry registry,
    IFederationAuthorityKeys keys,
    IOptions<ChronicleOptions> options,
    TimeProvider timeProvider,
    ILogger<FederationAuthority> logger) : Grain, IFederationAuthority
{
    static readonly TimeSpan _clockSkew = TimeSpan.FromMinutes(5);
    static readonly byte[] _unknownTokenHash = SHA256.HashData(Encoding.UTF8.GetBytes("no such enrollment"));

    FederationHostedOptions Hosted => options.Value.Federation.Hosted;

    /// <inheritdoc/>
    public async Task<string> EnsureAuthority()
    {
        EnsureEnabled();
        return FederationCertificateAuthority.Fingerprint(await GetAuthority());
    }

    /// <inheritdoc/>
    public async Task<FederationEnrollmentCreatedResult> CreateEnrollment(string subject, string instance)
    {
        EnsureEnabled();
        if (!Uri.TryCreate(Hosted.PublicEndpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidFederationEnrollment("Federation:Hosted:PublicEndpoint must be an absolute https URI. It has no default.");
        }

        instance = string.IsNullOrWhiteSpace(instance) ? Guid.NewGuid().ToString("N")[..12] : instance;

        // Validates the segments before anything is created.
        _ = FederationIdentities.Create(Hosted.TrustDomain, subject, instance);

        var authority = await GetAuthority();
        var now = timeProvider.GetUtcNow();
        var id = Guid.NewGuid().ToString("N");
        var secret = Base64Url(RandomNumberGenerator.GetBytes(32));
        var expiresAt = now.Add(Hosted.EnrollmentLifetime);
        var createdBy = ActingIdentity();

        await registry.Append(id, new FederationEnrollmentCreated(subject, instance, HashSecret(secret), now, expiresAt, createdBy));
        logger.EnrollmentCreated(id, subject, instance, expiresAt);

        var code = new FederationEnrollmentCode(endpoint.ToString(), FederationCertificateAuthority.Fingerprint(authority), id, secret);
        return new(id, code.Format(), expiresAt);
    }

    /// <inheritdoc/>
    public async Task RevokeEnrollment(string enrollmentId)
    {
        EnsureEnabled();
        var enrollment = await registry.FindEnrollment(enrollmentId)
            ?? throw new InvalidFederationEnrollment("the enrollment is not known");

        var revokedBy = ActingIdentity();
        if (!enrollment.Revoked)
        {
            await registry.Append(enrollmentId, new FederationEnrollmentRevoked(revokedBy));
        }

        foreach (var certificate in (await registry.GetIssuedCertificates()).Where(_ => _.EnrollmentId == enrollmentId && !_.Revoked))
        {
            await registry.Append(certificate.Serial, new FederationCertificateRevoked(certificate.Identity, revokedBy));
            logger.CertificateRevoked(certificate.Serial, certificate.Identity);
        }

        logger.EnrollmentRevoked(enrollmentId);
    }

    /// <inheritdoc/>
    public async Task<FederationIssuance> Redeem(string enrollmentId, string secret, byte[] certificateRequest)
    {
        if (!Hosted.Enabled)
        {
            return FederationIssuance.Rejected;
        }

        var now = timeProvider.GetUtcNow();
        var enrollment = await registry.FindEnrollment(enrollmentId ?? string.Empty);

        // The comparison always runs, against a fixed hash when the enrollment is unknown, so the time taken does not tell whether it exists.
        var provided = SHA256.HashData(Encoding.UTF8.GetBytes(secret ?? string.Empty));
        var expected = enrollment is null ? _unknownTokenHash : Convert.FromBase64String(enrollment.TokenHash);
        var secretMatches = CryptographicOperations.FixedTimeEquals(provided, expected);

        // A redeemed code is not refused here: a retry of the same certificate request inside the grace is answered, and Issue decides that.
        if (enrollment is null || !secretMatches || enrollment.Revoked || (!enrollment.Redeemed && now >= enrollment.ExpiresAt))
        {
            logger.EnrollmentRefused();
            return FederationIssuance.Rejected;
        }

        var identity = FederationIdentities.Create(Hosted.TrustDomain, enrollment.Subject, enrollment.Instance);
        return await Issue(enrollment.Id, enrollment.Subject, enrollment.Instance, identity, certificateRequest, FederationIssuanceReasons.Enrollment, $"enrollment:{enrollment.Id}");
    }

    /// <inheritdoc/>
    public async Task<FederationIssuance> Renew(byte[] presentedCertificate, byte[] certificateRequest)
    {
        if (!Hosted.Enabled)
        {
            return FederationIssuance.Rejected;
        }

        X509Certificate2 presented;
        try
        {
            presented = X509CertificateLoader.LoadCertificate(presentedCertificate);
        }
        catch (CryptographicException)
        {
            return FederationIssuance.Rejected;
        }

        using (presented)
        {
            var authority = await GetAuthority();
            var now = timeProvider.GetUtcNow();
            if (!FederationCertificateAuthority.ChainsTo(presented, authority, now, FederationCertificateAuthority.ClientAuthentication))
            {
                logger.RenewalRefused();
                return FederationIssuance.Rejected;
            }

            var issued = await registry.FindIssuedCertificate(presented.SerialNumber);
            if (issued?.Revoked != false || FederationCertificateAuthority.GetIdentity(presented) != issued.Identity)
            {
                logger.RenewalRefused();
                return FederationIssuance.Rejected;
            }

            var requestKey = FederationCertificateAuthority.RequestKey(certificateRequest);
            var all = (await registry.GetIssuedCertificates()).Where(_ => _.Identity == issued.Identity && _.Serial != issued.Serial).ToList();
            var live = all.Where(_ => !_.Revoked).ToList();
            var bySerial = all.ToDictionary(_ => _.Serial, StringComparer.Ordinal);
            var successors = live.Where(_ => IsReplacementOf(_, issued, bySerial)).ToList();
            if (successors.Count > 0)
            {
                // The presented certificate has a replacement that was not confirmed. It may still ask once more for the same key, inside the grace:
                // the replacement may never have reached the peer. After the grace it is revoked, so an unconfirmed replacement can never keep an
                // older certificate renewable.
                // The deadline is fixed by the first replacement issued for this request, revoked retries included, so retrying cannot extend it.
                // A replacement is identified by the serial it recorded as its predecessor. Only a certificate issued before lineage was recorded falls back to issuance order.
                var firstReplacement = all.Where(_ => successors.Contains(_) || _.PredecessorSerial == issued.Serial || (_.PredecessorSerial is null && _.Serial != issued.PredecessorSerial && _.EnrollmentId == issued.EnrollmentId && _.Reason == FederationIssuanceReasons.Renewal && requestKey is not null && _.RequestKey == requestKey && _.NotBefore >= issued.NotBefore)).OrderBy(_ => _.NotBefore).First();
                if (now >= IssuedAt(firstReplacement) + Hosted.EnrollmentLifetime)
                {
                    await Revoke(issued, "renewal grace expired");
                    logger.RenewalRefused();
                    return FederationIssuance.Rejected;
                }

                if (requestKey is null || !successors.Exists(_ => _.RequestKey == requestKey))
                {
                    logger.RenewalRefused();
                    return FederationIssuance.Rejected;
                }
            }

            var renewed = await Issue(issued.EnrollmentId, issued.Subject, issued.Instance, issued.Identity, certificateRequest, FederationIssuanceReasons.Renewal, issued.Identity, issued.Serial);
            if (renewed.Outcome == FederationIssuanceOutcome.Issued)
            {
                // The certificate that was renewed stays valid until the replacement is confirmed, so a replacement that never reached the peer
                // cannot leave it without an identity. Presenting a certificate confirms the one before it: every older certificate is superseded.
                // A retry of the same request replaces the unconfirmed certificate it answers.
                foreach (var superseded in live.Where(_ => _.Serial == issued.PredecessorSerial || (_.PredecessorSerial != issued.Serial && IsNewerThan(issued, _)) || (_.RequestKey is not null && _.RequestKey == requestKey)))
                {
                    await Revoke(superseded, "renewal");
                }
            }

            return renewed;
        }
    }

    /// <summary>
    /// A replacement descends from the presented certificate through the recorded predecessors, also through revoked certificates in between,
    /// so a revocation that failed to be recorded cannot let an older certificate renew past a live descendant. Where a hop has no recorded
    /// lineage, issuance order decides for that hop.
    /// </summary>
    /// <param name="candidate">The live certificate that may be a replacement.</param>
    /// <param name="presented">The certificate that was presented to renew.</param>
    /// <param name="bySerial">All other certificates of the identity by serial number.</param>
    /// <returns>True if the candidate descends from the presented certificate.</returns>
    static bool IsReplacementOf(FederationIssuedCertificateState candidate, FederationIssuedCertificateState presented, Dictionary<string, FederationIssuedCertificateState> bySerial)
    {
        var current = candidate;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(current.Serial))
        {
            if (current.PredecessorSerial is null || !bySerial.TryGetValue(current.PredecessorSerial, out var parent))
            {
                return current.PredecessorSerial == presented.Serial || (current.PredecessorSerial is null && current.Serial != presented.PredecessorSerial && IsNewerThan(current, presented));
            }

            if (parent.Serial == presented.Serial)
            {
                return true;
            }

            current = parent;
        }

        return false;
    }

    static bool IsNewerThan(FederationIssuedCertificateState candidate, FederationIssuedCertificateState other) =>
        candidate.NotBefore > other.NotBefore || (candidate.NotBefore == other.NotBefore && string.CompareOrdinal(candidate.Serial, other.Serial) > 0);

    static DateTimeOffset IssuedAt(FederationIssuedCertificateState certificate) => certificate.NotBefore + _clockSkew;

    static string HashSecret(string secret) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    static string ActingIdentity() => RequestContext.Get(WellKnownKeys.UserIdentity) is string user && !string.IsNullOrWhiteSpace(user) ? user : "system";

    void EnsureEnabled()
    {
        if (!Hosted.Enabled)
        {
            throw new InvalidFederationEnrollment("hosted federation is not enabled. Set Federation:Hosted:Enabled.");
        }
    }

    async Task<X509Certificate2> GetAuthority()
    {
        var (certificate, created) = await keys.GetOrCreate();
        if (created || await registry.GetAuthority() is null)
        {
            await registry.Append("authority", new FederationAuthorityCreated(
                FederationCertificateAuthority.Fingerprint(certificate),
                Hosted.TrustDomain,
                new DateTimeOffset(certificate.NotBefore),
                new DateTimeOffset(certificate.NotAfter)));
            logger.AuthorityCreated(FederationCertificateAuthority.Fingerprint(certificate));
        }

        return certificate;
    }

    async Task Revoke(FederationIssuedCertificateState certificate, string revokedBy)
    {
        await registry.Append(certificate.Serial, new FederationCertificateRevoked(certificate.Identity, revokedBy));
        logger.CertificateRevoked(certificate.Serial, certificate.Identity);
    }

    async Task<FederationIssuance> Issue(string enrollmentId, string subject, string instance, string identity, byte[] certificateRequest, string reason, string actedBy, string? predecessorSerial = null)
    {
        var authority = await GetAuthority();
        var now = timeProvider.GetUtcNow();
        var authorityExpires = new DateTimeOffset(authority.NotAfter);
        if (now >= authorityExpires)
        {
            // An expired authority cannot be chained to, so nothing it signs is of any use. The operator has to replace the authority; see the federation documentation.
            logger.AuthorityExpired(authorityExpires);
            return FederationIssuance.Rejected;
        }

        // A certificate never outlives the authority that signed it.
        var notAfter = now.Add(Hosted.CertificateLifetime);
        if (notAfter > authorityExpires)
        {
            notAfter = authorityExpires;
        }

        X509Certificate2 certificate;
        try
        {
            certificate = FederationCertificateAuthority.IssueClient(authority, certificateRequest, identity, now.Subtract(_clockSkew), notAfter);
        }
        catch (InvalidFederationCertificateRequest)
        {
            logger.CertificateRequestInvalid();
            return FederationIssuance.InvalidRequest;
        }

        using (certificate)
        {
            // A code is single use. The claim is made after the request was found to be valid, so a bad request does not burn the code, and
            // it is the event log that decides between concurrent redemptions, not the order this grain happens to serve them in.
            var requestKey = FederationCertificateAuthority.RequestKey(certificateRequest);
            IReadOnlyList<FederationIssuedCertificateState> supersededByRetry = [];
            if (reason == FederationIssuanceReasons.Enrollment && !await registry.ClaimRedemption(enrollmentId, certificate.SerialNumber))
            {
                // The code is spent. The one request it may still answer is a retry of the request it was spent on, inside the grace: the response
                // may never have reached the peer. It answers with a fresh certificate for the same key and replaces the unconfirmed one.
                var earlier = (await registry.GetIssuedCertificates())
                    .Where(_ => _.EnrollmentId == enrollmentId && _.Reason == FederationIssuanceReasons.Enrollment && requestKey is not null && _.RequestKey == requestKey)
                    .ToList();

                // The deadline is fixed by the first certificate issued for this request, revoked retries included, so retrying cannot extend it.
                if (!earlier.Exists(_ => !_.Revoked) || now >= IssuedAt(earlier.OrderBy(_ => _.NotBefore).First()) + Hosted.EnrollmentLifetime)
                {
                    logger.EnrollmentRefused();
                    return FederationIssuance.Rejected;
                }

                supersededByRetry = earlier.Where(_ => !_.Revoked).ToList();
            }

            // Recorded before it is handed out: a certificate that is not in the registry is never accepted.
            await registry.Append(certificate.SerialNumber, new FederationCertificateIssued(enrollmentId, subject, instance, identity, new DateTimeOffset(certificate.NotBefore), new DateTimeOffset(certificate.NotAfter), reason, actedBy, requestKey, predecessorSerial));
            logger.CertificateIssued(certificate.SerialNumber, identity, new DateTimeOffset(certificate.NotAfter), reason);

            // The earlier unconfirmed certificate is revoked only once its replacement is recorded, so a failed append leaves the retry possible.
            foreach (var superseded in supersededByRetry)
            {
                await Revoke(superseded, "enrollment retried");
            }

            return new(
                FederationIssuanceOutcome.Issued,
                Convert.ToBase64String(certificate.RawData),
                Convert.ToBase64String(authority.RawData),
                identity,
                certificate.SerialNumber,
                new DateTimeOffset(certificate.NotAfter),
                Hosted.PublicEndpoint ?? string.Empty);
        }
    }
}
