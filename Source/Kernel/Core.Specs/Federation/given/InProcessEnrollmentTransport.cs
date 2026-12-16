// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// An <see cref="IFederationEnrollmentTransport"/> that talks to an authority in the same process, and counts its calls.
/// </summary>
/// <param name="issuingAuthority">The authority to talk to.</param>
/// <param name="authorityCertificate">The authority certificate it serves.</param>
public class InProcessEnrollmentTransport(IFederationAuthority issuingAuthority, X509Certificate2 authorityCertificate) : IFederationEnrollmentTransport
{
    /// <summary>
    /// Gets or sets whether the authority presents a certificate that does not match the fingerprint in the code.
    /// </summary>
    public bool PresentsAnotherAuthority { get; set; }

    /// <summary>
    /// Gets or sets whether the answer to a redemption or renewal is lost on its way back, after the authority acted on it.
    /// </summary>
    public bool LosesTheAnswer { get; set; }

    /// <summary>
    /// Gets the number of times an authority certificate was fetched.
    /// </summary>
    public int Fetches { get; private set; }

    /// <summary>
    /// Gets the number of times an enrollment was redeemed.
    /// </summary>
    public int Redemptions { get; private set; }

    /// <summary>
    /// Gets the number of times a certificate was renewed.
    /// </summary>
    public int Renewals { get; private set; }

    /// <inheritdoc/>
    public Task<X509Certificate2?> GetAuthority(Uri endpoint, string authorityFingerprint, CancellationToken cancellationToken)
    {
        Fetches++;
        return Task.FromResult<X509Certificate2?>(PresentsAnotherAuthority ? null : X509CertificateLoader.LoadCertificate(authorityCertificate.RawData));
    }

    /// <inheritdoc/>
    public Task<FederationIssuance> Redeem(Uri endpoint, X509Certificate2 authority, FederationRedeemRequest request, CancellationToken cancellationToken)
    {
        Redemptions++;
        var issuance = issuingAuthority.Redeem(request.EnrollmentId, request.Secret, Convert.FromBase64String(request.Csr));
        return LosesTheAnswer ? Lose(issuance) : issuance;
    }

    /// <inheritdoc/>
    public Task<FederationIssuance> Renew(Uri endpoint, X509Certificate2 authority, X509Certificate2 clientCertificate, FederationRenewRequest request, CancellationToken cancellationToken)
    {
        Renewals++;
        var issuance = issuingAuthority.Renew(clientCertificate.RawData, Convert.FromBase64String(request.Csr));
        return LosesTheAnswer ? Lose(issuance) : issuance;
    }

    static async Task<FederationIssuance> Lose(Task<FederationIssuance> acted)
    {
        await acted;
        return FederationIssuance.Unanswered;
    }
}
