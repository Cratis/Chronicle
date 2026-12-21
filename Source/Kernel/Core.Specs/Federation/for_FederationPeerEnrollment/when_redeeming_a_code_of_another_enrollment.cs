// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_code_of_another_enrollment : given.a_peer_enrollment
{
    FederationRedemption _first;
    FederationRedemption _second;
    FederationEnrolledIdentity _held;

    async Task Because()
    {
        _first = await _peer.Redeem((await _authority.CreateEnrollment("acme", "prod")).Code);
        _second = await _peer.Redeem((await _authority.CreateEnrollment("acme", "staging")).Code);
        _held = await _identities.Get();
    }

    [Fact] void should_replace_the_identity() => _second.AlreadyEnrolled.ShouldBeFalse();
    [Fact] void should_hold_the_new_certificate() => _held.Serial.ShouldEqual(_second.Serial);
    [Fact] void should_not_hold_the_old_certificate() => _held.Serial.ShouldNotEqual(_first.Serial);
    [Fact] void should_install_it_as_an_enrollment() => string.Join(',', _identities.Reasons).ShouldEqual($"{FederationIssuanceReasons.Enrollment},{FederationIssuanceReasons.Enrollment}");
}
