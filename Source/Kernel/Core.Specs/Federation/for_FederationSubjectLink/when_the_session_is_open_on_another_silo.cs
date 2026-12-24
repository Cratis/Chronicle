// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationSubjectLink;

public class when_the_session_is_open_on_another_silo : Specification
{
    List<FederationSubjectLink> _links;

    async Task Because()
    {
        var registry = Substitute.For<IFederationCertificateRegistry>();
        registry.GetPolicies().Returns(Task.FromResult<IReadOnlyList<FederationPolicyState>>([new FederationPolicyState("acme", FederationPolicyStatus.Active, [], "admin")]));
        var session = Substitute.For<IFederationSession>();
        session.IsOpen().Returns(true);
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IFederationSession>("acme").Returns(session);

        // This silo never took the call, so its own record has no session.
        _links = [.. await FederationSubjectLink.AllSubjectLinks(registry, new FederationStatus(), grains)];
    }

    [Fact] void should_report_the_subject_as_connected() => _links.Single().Connected.ShouldBeTrue();
}
