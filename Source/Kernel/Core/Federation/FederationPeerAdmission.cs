// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationPeerAdmission"/>.
/// </summary>
/// <param name="registry">The <see cref="IFederationCertificateRegistry"/> holding the issued certificates and the policies.</param>
/// <param name="keys">The <see cref="IFederationAuthorityKeys"/> holding the authority certificate.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
[Singleton]
public class FederationPeerAdmission(
    IFederationCertificateRegistry registry,
    IFederationAuthorityKeys keys,
    IOptions<ChronicleOptions> options,
    TimeProvider timeProvider) : IFederationPeerAdmission
{
    /// <inheritdoc/>
    public async Task<FederationAdmission> Admit(X509Certificate2? certificate)
    {
        var federation = options.Value.Federation;
        if (!federation.Enabled || (!federation.Hosted.Enabled && !federation.Trust.IsConfigured))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NotEnabled);
        }

        if (certificate is null)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NoCertificate);
        }

        // A certificate that chains to the root of an authority this kernel trusts but does not run is decided by that root and the policy
        // of its subject. A certificate that does not chain to it falls through to the hosted authority, so both kinds can be admitted.
        if (federation.Trust.IsConfigured && FederationTrustRoots.Load(federation.Trust.RootPath) is { } trusted &&
            FederationCertificateAuthority.ChainsTo(certificate, trusted, timeProvider.GetUtcNow(), FederationCertificateAuthority.ClientAuthentication))
        {
            return await AdmitTrusted(certificate, federation.Trust.Domain);
        }

        if (!federation.Hosted.Enabled)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NotChained);
        }

        if (await registry.GetAuthority() is null)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NoAuthority);
        }

        var (authority, _) = await keys.GetOrCreate();
        if (!FederationCertificateAuthority.ChainsTo(certificate, authority, timeProvider.GetUtcNow(), FederationCertificateAuthority.ClientAuthentication))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NotChained);
        }

        var identity = FederationCertificateAuthority.GetIdentity(certificate);
        if (!FederationIdentities.TryParse(identity, out var trustDomain, out var subject, out var instance))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.WrongIdentity);
        }

        if (!string.Equals(trustDomain, federation.Hosted.TrustDomain, StringComparison.Ordinal))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.WrongTrustDomain);
        }

        var issued = await registry.FindIssuedCertificate(certificate.SerialNumber);
        if (issued is null)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.NotIssued);
        }

        if (issued.Revoked)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.CertificateRevoked);
        }

        if (issued.Identity != identity || issued.Subject != subject || issued.Instance != instance)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.SubjectMismatch);
        }

        // A revocation can land between the claim of a redemption and the recording of its certificate, which leaves a certificate that
        // is not itself revoked. The enrollment it descends from is the authority on that.
        var enrollment = await registry.FindEnrollment(issued.EnrollmentId);
        if (enrollment?.Revoked != false)
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.EnrollmentRevoked);
        }

        // One live instance per subject: the newest certificate the authority issued for the subject is the only one admitted, so an older
        // certificate, of another instance or a leaked predecessor, can never take the session of the current one.
        var now = timeProvider.GetUtcNow();
        var current = (await registry.GetIssuedCertificates())
            .Where(_ => _.Subject == subject && !_.Revoked && _.NotAfter > now)
            .Append(issued)
            .OrderByDescending(_ => _.NotBefore)
            .ThenByDescending(_ => _.Serial, StringComparer.Ordinal)
            .First();
        if (!string.Equals(current.Serial, issued.Serial, StringComparison.Ordinal))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.Superseded);
        }

        return await Decide(subject, instance);
    }

    async Task<FederationAdmission> AdmitTrusted(X509Certificate2 certificate, string trustDomain)
    {
        var identity = FederationCertificateAuthority.GetIdentity(certificate);
        if (!FederationIdentities.TryParse(identity, out var domain, out var subject, out var instance))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.WrongIdentity);
        }

        if (!string.Equals(domain, trustDomain, StringComparison.Ordinal))
        {
            return FederationAdmission.Refused(FederationAdmissionRefusal.WrongTrustDomain);
        }

        return await Decide(subject, instance);
    }

    async Task<FederationAdmission> Decide(string subject, string instance)
    {
        var policy = await registry.FindPolicy(subject);
        return policy?.Status switch
        {
            null => FederationAdmission.Refused(FederationAdmissionRefusal.NoPolicy),
            FederationPolicyStatus.Suspended => FederationAdmission.Refused(FederationAdmissionRefusal.Suspended),
            FederationPolicyStatus.Revoked => FederationAdmission.Refused(FederationAdmissionRefusal.Revoked),
            _ => new FederationAdmission(FederationAdmissionRefusal.None, subject, instance, policy)
        };
    }
}
