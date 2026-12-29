// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_the_same_code_over_an_unreadable_identity : given.a_peer_with_an_unreadable_identity
{
    int _appendedBefore;
    Exception _error;

    async Task Because()
    {
        _appendedBefore = _peerRegistry.Appended.Count;
        _error = await Catch.Exception(() => _peer.Redeem(_usedCode));
    }

    [Fact] void should_say_that_the_identity_is_unreadable() => _error.ShouldBeOfExactType<FederationIdentityUnreadable>();
    [Fact] void should_not_contact_the_authority() => (_transport.Fetches, _transport.Redemptions).ShouldEqual((0, 0));
    [Fact] void should_not_record_anything() => _peerRegistry.Appended.Count.ShouldEqual(_appendedBefore);
}
