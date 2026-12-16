// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_the_answer_to_a_redemption_is_lost : given.a_peer_enrollment
{
    InvalidFederationEnrollment _failure;
    bool _keptTheKey;
    FederationRedemption _retried;

    async Task Because()
    {
        var code = (await _authority.CreateEnrollment("acme", "prod")).Code;

        _transport.LosesTheAnswer = true;
        _failure = await Catch.Exception<InvalidFederationEnrollment>(() => _peer.Redeem(code));
        _keptTheKey = _identities.Pending is not null;

        _transport.LosesTheAnswer = false;
        _retried = await _peer.Redeem(code);
    }

    [Fact] void should_fail_the_attempt() => _failure.ShouldNotBeNull();
    [Fact] void should_keep_the_key_for_the_retry() => _keptTheKey.ShouldBeTrue();
    [Fact] void should_enroll_on_the_retry() => _retried.AlreadyEnrolled.ShouldBeFalse();
    [Fact] void should_have_installed_the_identity() => _identities.Reasons.Count.ShouldEqual(1);
}
