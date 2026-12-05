// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions.when_an_external_authority_issues_a_token_for_a_listed_application;

public class and_the_caller_is_an_administrator : given.a_decision_point
{
    void Establish()
    {
        _internalAuthority = false;
        _enrollingApplications = ["billing-app"];
        _managingApplications = ["operator-app"];
        _applicationClaim = null;
        _administrators.IsAuthorized(default!).ReturnsForAnyArgs(true);
    }

    [Fact]
    public Task should_allow_enrollment() => CheckGrant("billing-app", WellKnownCapabilities.EnrollFederation);

    [Fact]
    public Task should_allow_management() => CheckGrant("operator-app", WellKnownCapabilities.ManageFederation);

    async Task CheckGrant(string clientId, Capability capability)
    {
        var token = new ClaimsPrincipal(ExternalIdentity(new Claim("client_id", clientId)));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Allowed, AuthorizationReason.Granted);
    }
}
