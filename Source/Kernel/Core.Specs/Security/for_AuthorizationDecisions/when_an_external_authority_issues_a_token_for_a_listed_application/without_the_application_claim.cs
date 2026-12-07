// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions.when_an_external_authority_issues_a_token_for_a_listed_application;

public class without_the_application_claim : given.a_decision_point
{
    void Establish()
    {
        _internalAuthority = false;
        _enrollingApplications = ["billing-app"];
        _managingApplications = ["operator-app"];
        _applicationClaim = AppOnly;
        _administrators.IsAuthorized(default!).ReturnsForAnyArgs(false);
    }

    [Fact]
    public Task should_deny_enrollment() => CheckDenial("billing-app", WellKnownCapabilities.EnrollFederation);

    [Fact]
    public Task should_deny_management() => CheckDenial("operator-app", WellKnownCapabilities.ManageFederation);

    async Task CheckDenial(string clientId, Capability capability)
    {
        var token = new ClaimsPrincipal(ExternalIdentity(
            new Claim("sub", "subject"),
            new Claim("client_id", clientId),
            new Claim("azp", clientId),
            new Claim("scp", "user_impersonation")));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Denied, AuthorizationReason.NotGranted);
        await _administrators.Received(1).IsAuthorized(token);
    }
}
