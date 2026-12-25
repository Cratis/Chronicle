// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationPeerGate;

public class when_deciding_about_a_caller : given.a_federation_authority
{
    static readonly IPAddress _stranger = IPAddress.Parse("203.0.113.7");
    static readonly IPAddress _peer = IPAddress.Parse("198.51.100.9");

    FederationPeerGateDecision _hosted;
    FederationPeerGateDecision _pinned;
    FederationPeerGateDecision _pinnedAndRevoked;
    FederationPeerGateDecision _selfSigned;
    FederationPeerGateDecision _noCertificate;
    FederationPeerGateDecision _strangerThatKeepsCalling;
    FederationPeerGateDecision _peerFromAnotherAddressMeanwhile;

    async Task Because()
    {
        var (issuance, key) = await Redeem(await Enroll("acme", "prod"));
        key.Dispose();
        using var hosted = CertificateOf(issuance);
        using var pinned = SelfSigned("CN=pinned");
        using var revoked = SelfSigned("CN=revoked");
        using var unknown = SelfSigned("CN=nobody");

        var registry = Substitute.For<IFederationRegistry>();
        registry.GetGrants().Returns(
        [
            new FederationGrantState("partner", CertificatePin.From(pinned).ToString(), "Shop", ["Default"], true, [], false, FederationOrigin.Runtime, [], []),
            new FederationGrantState("former", CertificatePin.From(revoked).ToString(), "Shop", ["Default"], true, [], true, FederationOrigin.Runtime, [], [])
        ]);
        var gate = new FederationPeerGate(registry, _registry, _keys, new FederationEnrollmentRateLimiter(_time), Options.Create(_options), _time);

        _hosted = await gate.Decide(hosted, _peer);
        _pinned = await gate.Decide(pinned, _peer);
        _pinnedAndRevoked = await gate.Decide(revoked, _peer);
        _noCertificate = await gate.Decide(null, IPAddress.Parse("192.0.2.1"));
        _selfSigned = await gate.Decide(unknown, _stranger);
        for (var call = 0; call < FederationPeerGate.UnknownPeerCallsPerMinute; call++)
        {
            _strangerThatKeepsCalling = await gate.Decide(unknown, _stranger);
        }

        _strangerThatKeepsCalling = await gate.Decide(unknown, _stranger);
        _peerFromAnotherAddressMeanwhile = await gate.Decide(hosted, _peer);
    }

    static X509Certificate2 SelfSigned(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new CertificateRequest(subject, key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    [Fact] void should_let_a_peer_with_a_certificate_of_the_authority_through() => _hosted.ShouldEqual(FederationPeerGateDecision.Known);
    [Fact] void should_let_a_pinned_peer_through() => _pinned.ShouldEqual(FederationPeerGateDecision.Known);
    [Fact] void should_let_a_peer_whose_grant_was_revoked_through_to_be_denied_by_the_service() => _pinnedAndRevoked.ShouldEqual(FederationPeerGateDecision.Known);
    [Fact] void should_turn_away_a_certificate_nobody_pinned_or_issued() => _selfSigned.ShouldEqual(FederationPeerGateDecision.Unknown);
    [Fact] void should_turn_away_a_caller_without_a_certificate() => _noCertificate.ShouldEqual(FederationPeerGateDecision.Unknown);
    [Fact] void should_stop_looking_at_a_stranger_that_keeps_calling() => _strangerThatKeepsCalling.ShouldEqual(FederationPeerGateDecision.Throttled);
    [Fact] void should_keep_serving_a_peer_while_a_stranger_is_throttled() => _peerFromAnotherAddressMeanwhile.ShouldEqual(FederationPeerGateDecision.Known);
}
