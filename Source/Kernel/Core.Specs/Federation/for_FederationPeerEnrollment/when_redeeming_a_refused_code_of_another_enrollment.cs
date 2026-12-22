// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_refused_code_of_another_enrollment : given.a_peer_enrollment
{
    FederationRedemption _first;
    Exception _error;
    FederationEnrolledIdentity _held;

    async Task Because()
    {
        _first = await _peer.Redeem((await _authority.CreateEnrollment("acme", "prod")).Code);
        var other = await _authority.CreateEnrollment("acme", "staging");
        await _authority.RevokeEnrollment(other.Id);
        _error = await Catch.Exception(() => _peer.Redeem(other.Code));
        _held = await _identities.Get();
    }

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<InvalidFederationEnrollment>();
    [Fact] void should_keep_the_identity_it_held() => _held.Serial.ShouldEqual(_first.Serial);
}
