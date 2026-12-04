// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions.when_an_external_authority_issues_a_token_for_a_listed_application;

public class and_it_carries_the_application_claim : given.a_decision_point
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
    public Task should_allow_enrollment_with_a_client_id() => CheckGrant("client_id", "billing-app", WellKnownCapabilities.EnrollFederation);

    [Fact]
    public Task should_allow_management_with_a_client_id() => CheckGrant("client_id", "operator-app", WellKnownCapabilities.ManageFederation);

    [Theory]
    [InlineData("billing-app", "chronicle.federation.enroll")]
    [InlineData("operator-app", "chronicle.federation.manage")]
    public Task should_allow_with_an_authorized_party(string clientId, string capability) => CheckGrant("azp", clientId, capability);

    async Task CheckGrant(string type, string clientId, Capability capability)
    {
        var token = new ClaimsPrincipal(ExternalIdentity(new Claim(type, clientId), new Claim("idtyp", "app")));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Allowed, AuthorizationReason.Granted);
        LookupShouldNotHaveBeenCalled();
    }
}
