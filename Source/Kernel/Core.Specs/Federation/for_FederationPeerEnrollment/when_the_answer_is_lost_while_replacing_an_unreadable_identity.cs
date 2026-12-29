// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_the_answer_is_lost_while_replacing_an_unreadable_identity : given.a_peer_with_an_unreadable_identity
{
    Exception _error;
    FederationRedemption _redeemed;
    FederationEnrolledIdentity _held;

    async Task Because()
    {
        var code = await NewCode();
        _transport.LosesTheAnswer = true;
        _error = await Catch.Exception(() => _peer.Redeem(code));
        _transport.LosesTheAnswer = false;
        _redeemed = await _peer.Redeem(code);
        _held = await _identities.Get();
    }

    [Fact] void should_fail_the_first_attempt() => _error.ShouldBeOfExactType<InvalidFederationEnrollment>();
    [Fact] void should_enroll_with_the_same_code_and_key_on_the_next() => _held.Serial.ShouldEqual(_redeemed.Serial);
}
