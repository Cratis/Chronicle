// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerAdmission;

public class when_the_certificate_chains_to_a_trusted_root : given.a_trusted_root_admission
{
    async Task Because()
    {
        await SetPolicy("acme");
        _admitted = await AdmitTrusted(SignedBy(_root, Identity("acme")));
    }

    [Fact] void should_admit_the_peer() => _admitted.IsAdmitted.ShouldBeTrue();
    [Fact] void should_give_the_subject_of_the_identity() => _admitted.Subject.ShouldEqual("acme");
    [Fact] void should_give_the_target_decided_by_the_policy() => _admitted.Policy.EntryFor(FederationDirection.AcceptorOutbound).EventStore.ShouldEqual(TargetStore);
}
