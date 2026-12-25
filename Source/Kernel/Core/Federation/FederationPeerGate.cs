// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Turns away callers of the federation service that this kernel has never known, before a request of theirs is read. The handshake of the
/// federation listener accepts any certificate, because identity is decided afterwards by pin, or by chain and registry. Without this gate a
/// stranger's request is routed by the event store and namespace it names before anything decides who is asking, which costs work and memory
/// per request and can be repeated without end.
/// </summary>
/// <remarks>
/// A peer is known when its certificate is pinned in a grant, revoked or not, or chains to this kernel's authority. A known peer that is not
/// admitted is still answered by the service, with the same denied answer as before, so nothing changes for a peer whose grant or policy was
/// revoked. Only a caller that was never a peer is refused here.
/// </remarks>
/// <param name="registry">The <see cref="IFederationRegistry"/> holding the pinned grants.</param>
/// <param name="certificates">The <see cref="IFederationCertificateRegistry"/> telling whether this kernel has an authority.</param>
/// <param name="keys">The <see cref="IFederationAuthorityKeys"/> holding the authority certificate.</param>
/// <param name="limiter">The <see cref="FederationEnrollmentRateLimiter"/> counting the calls of unknown peers per source.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
[Singleton]
public class FederationPeerGate(
    IFederationRegistry registry,
    IFederationCertificateRegistry certificates,
    IFederationAuthorityKeys keys,
    FederationEnrollmentRateLimiter limiter,
    IOptions<ChronicleOptions> options,
    TimeProvider timeProvider)
{
    /// <summary>
    /// How many calls an unknown peer may make from one source address in a minute before the source is refused without being looked at.
    /// </summary>
    public const int UnknownPeerCallsPerMinute = 30;

    /// <summary>
    /// Decides whether a call to the federation service is let through to it.
    /// </summary>
    /// <param name="certificate">The client certificate of the connection.</param>
    /// <param name="source">The address the call came from.</param>
    /// <returns>The <see cref="FederationPeerGateDecision"/>.</returns>
    public async Task<FederationPeerGateDecision> Decide(X509Certificate2? certificate, IPAddress? source)
    {
        if (limiter.IsThrottled(source, FederationEnrollmentBudget.UnknownPeer))
        {
            return FederationPeerGateDecision.Throttled;
        }

        if (await IsKnown(certificate))
        {
            return FederationPeerGateDecision.Known;
        }

        limiter.TryAcquire(source, UnknownPeerCallsPerMinute, FederationEnrollmentBudget.UnknownPeer);
        return FederationPeerGateDecision.Unknown;
    }

    async Task<bool> IsKnown(X509Certificate2? certificate)
    {
        if (certificate is null)
        {
            return false;
        }

        CertificatePin pin;
        try
        {
            pin = CertificatePin.From(certificate);
        }
        catch (CryptographicException)
        {
            return false;
        }

        // Every grant is compared, so that timing does not tell which pins exist.
        var pinned = false;
        foreach (var grant in await registry.GetGrants())
        {
            pinned |= Matches(grant, pin);
        }

        if (pinned)
        {
            return true;
        }

        var federation = options.Value.Federation;
        if (!federation.Hosted.Enabled || await certificates.GetAuthority() is null)
        {
            return false;
        }

        var (authority, _) = await keys.GetOrCreate();
        return FederationCertificateAuthority.ChainsTo(certificate, authority, timeProvider.GetUtcNow(), FederationCertificateAuthority.ClientAuthentication);
    }

    static bool Matches(FederationGrantState grant, CertificatePin pin)
    {
        try
        {
            return CertificatePin.Parse(grant.ClientPin).Equals(pin);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
