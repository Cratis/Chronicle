// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerAdmission;

public class when_a_trusted_root_peer_has_no_policy : given.a_trusted_root_admission
{
    async Task Because() => _admitted = await AdmitTrusted(SignedBy(_root, Identity("acme")));

    [Fact] void should_refuse_the_peer() => _admitted.IsAdmitted.ShouldBeFalse();
    [Fact] void should_say_there_is_no_policy() => _admitted.Refusal.ShouldEqual(FederationAdmissionRefusal.NoPolicy);
}
