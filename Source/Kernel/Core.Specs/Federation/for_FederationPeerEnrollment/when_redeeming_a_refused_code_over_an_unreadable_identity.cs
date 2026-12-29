// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_refused_code_over_an_unreadable_identity : given.a_peer_with_an_unreadable_identity
{
    Exception _error;

    async Task Because()
    {
        var refused = await _authority.CreateEnrollment("acme", "prod");
        await _authority.RevokeEnrollment(refused.Id);
        _error = await Catch.Exception(() => _peer.Redeem(refused.Code));
    }

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<InvalidFederationEnrollment>();
    [Fact] async Task should_keep_the_installed_identity() => (await _peerRegistry.GetInstalledIdentity()).ShouldEqual(_unreadable);
    [Fact] async Task should_not_leave_a_pending_key() => (await _peerRegistry.GetPendingKey()).ShouldBeNull();
}
