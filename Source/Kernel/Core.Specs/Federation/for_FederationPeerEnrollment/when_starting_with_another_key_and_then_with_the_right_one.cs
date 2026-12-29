// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_starting_with_another_key_and_then_with_the_right_one : given.a_peer_with_an_unreadable_identity
{
    int _appendedBefore;
    Exception _error;
    FederationEnrolledIdentity _held;

    async Task Because()
    {
        _appendedBefore = _peerRegistry.Appended.Count;
        _error = await Catch.Exception(() => _peer.RenewIfDue());

        using var restarted = new FederationEnrolledIdentities(_peerRegistry, given.KeyEncryptionKeyFile.Protection(_lostKeyPath));
        _held = await restarted.Get();
    }

    [Fact] void should_say_that_the_identity_is_unreadable() => _error.ShouldBeOfExactType<FederationIdentityUnreadable>();
    [Fact] void should_not_record_anything() => _peerRegistry.Appended.Count.ShouldEqual(_appendedBefore);
    [Fact] void should_hold_the_same_identity_under_the_right_key() => _held.Serial.ShouldEqual(_unreadable.Serial);
}
