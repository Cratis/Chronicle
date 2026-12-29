// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_new_code_with_an_enrollment_key_pending_for_an_unreadable_identity : given.a_peer_with_an_unreadable_identity
{
    FederationRedemption _redeemed;
    FederationEnrolledIdentity _held;

    async Task Establish()
    {
        var now = _time.GetUtcNow();
        (await _underTheLostKey.StagePendingKey(FederationIssuanceReasons.Enrollment, now, now, _unreadable.Serial))!.Value.Key.Dispose();
    }

    async Task Because()
    {
        _redeemed = await _peer.Redeem(await NewCode());
        _held = await _identities.Get();
    }

    [Fact] void should_hold_the_new_certificate() => _held.Serial.ShouldEqual(_redeemed.Serial);
}
