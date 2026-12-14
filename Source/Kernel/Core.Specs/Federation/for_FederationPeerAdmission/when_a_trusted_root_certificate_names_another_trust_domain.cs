// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerAdmission;

public class when_a_trusted_root_certificate_names_another_trust_domain : given.a_trusted_root_admission
{
    async Task Because()
    {
        await SetPolicy("acme");
        _admitted = await AdmitTrusted(SignedBy(_root, Identity("acme", domain: "elsewhere")));
    }

    [Fact] void should_refuse_the_peer() => _admitted.IsAdmitted.ShouldBeFalse();
    [Fact] void should_say_it_is_another_trust_domain() => _admitted.Refusal.ShouldEqual(FederationAdmissionRefusal.WrongTrustDomain);
}
