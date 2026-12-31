// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_new_code_while_the_previous_key_encryption_key_is_not_mounted : given.a_peer_with_an_unreadable_identity
{
    Exception _error;

    async Task Because()
    {
        using var identities = new FederationEnrolledIdentities(_peerRegistry, given.KeyEncryptionKeyFile.Protection(_keyFiles.Create(), previousPath: _keyFiles.Missing));
        using var peer = new FederationPeerEnrollment(identities, _transport, _time, NullLogger<FederationPeerEnrollment>.Instance);
        var code = await NewCode();
        _error = await Catch.Exception(() => peer.Redeem(code));
    }

    [Fact] void should_say_that_the_key_encryption_key_is_unavailable() => _error.ShouldBeOfExactType<FederationKeyEncryptionKeyUnavailable>();
    [Fact] void should_not_spend_the_code() => _transport.Redemptions.ShouldEqual(0);
    [Fact] async Task should_keep_the_installed_identity() => (await _peerRegistry.GetInstalledIdentity()).ShouldEqual(_unreadable);
}
