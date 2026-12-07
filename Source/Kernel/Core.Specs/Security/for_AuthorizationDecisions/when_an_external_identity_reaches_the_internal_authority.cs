// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions;

public class when_an_external_identity_reaches_the_internal_authority : given.a_decision_point
{
    void Establish()
    {
        _internalAuthority = true;
        _enrollingApplications = ["billing-app"];
        _managingApplications = ["operator-app"];
        _administrators.IsAuthorized(default!).ReturnsForAnyArgs(false);
    }

    [Fact] Task should_deny_enrollment() => CheckDenial("billing-app", WellKnownCapabilities.EnrollFederation);
    [Fact] Task should_deny_management() => CheckDenial("operator-app", WellKnownCapabilities.ManageFederation);

    async Task CheckDenial(string clientId, Capability capability)
    {
        var token = new ClaimsPrincipal(ExternalIdentity(new Claim("name", clientId), new Claim("client_id", clientId)));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Denied, AuthorizationReason.NotGranted);
    }
}
