// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerAdmission;

public class when_a_certificate_does_not_chain_to_the_trusted_root : given.a_trusted_root_admission
{
    async Task Because()
    {
        await SetPolicy("acme");
        _admitted = await AdmitTrusted(SignedBy(AnotherAuthority(), Identity("acme")));
    }

    [Fact] void should_refuse_the_peer() => _admitted.IsAdmitted.ShouldBeFalse();
    [Fact] void should_say_it_does_not_chain() => _admitted.Refusal.ShouldEqual(FederationAdmissionRefusal.NotChained);
}
