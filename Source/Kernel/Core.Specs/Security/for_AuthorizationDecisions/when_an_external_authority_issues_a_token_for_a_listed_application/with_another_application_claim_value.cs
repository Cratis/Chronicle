// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions.when_an_external_authority_issues_a_token_for_a_listed_application;

public class with_another_application_claim_value : given.a_decision_point
{
    void Establish()
    {
        _internalAuthority = false;
        _enrollingApplications = ["billing-app"];
        _managingApplications = ["operator-app"];
        _applicationClaim = AppOnly;
        _administrators.IsAuthorized(default!).ReturnsForAnyArgs(false);
    }

    [Theory]
    [InlineData("user")]
    [InlineData("App")]
    public Task should_deny_enrollment(string value) => CheckDenial("billing-app", WellKnownCapabilities.EnrollFederation, value);

    [Theory]
    [InlineData("user")]
    [InlineData("App")]
    public Task should_deny_management(string value) => CheckDenial("operator-app", WellKnownCapabilities.ManageFederation, value);

    async Task CheckDenial(string clientId, Capability capability, string value)
    {
        var token = new ClaimsPrincipal(ExternalIdentity(new Claim("client_id", clientId), new Claim("idtyp", value)));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Denied, AuthorizationReason.NotGranted);
    }
}
