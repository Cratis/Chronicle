// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerAdmission;

public class when_a_trusted_root_peer_policy_is_suspended : given.a_trusted_root_admission
{
    async Task Because()
    {
        await SetPolicy("acme");
        await _policies.Suspend("acme", "operator");
        _admitted = await AdmitTrusted(SignedBy(_root, Identity("acme")));
    }

    [Fact] void should_refuse_the_peer() => _admitted.IsAdmitted.ShouldBeFalse();
    [Fact] void should_say_it_is_suspended() => _admitted.Refusal.ShouldEqual(FederationAdmissionRefusal.Suspended);
}
