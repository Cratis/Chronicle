// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions.when_an_external_authority_issues_a_token_for_a_listed_application;

public class and_the_identity_is_not_from_the_external_authority : given.a_decision_point
{
    void Establish()
    {
        _internalAuthority = false;
        _enrollingApplications = ["billing-app"];
        _managingApplications = ["operator-app"];
        _applicationClaim = AppOnly;
        _administrators.IsAuthorized(default!).ReturnsForAnyArgs(false);
    }

    public static TheoryData<string> AuthenticationTypes() => new() { "Bearer", IdentityConstants.ApplicationScheme };

    [Theory]
    [MemberData(nameof(AuthenticationTypes))]
    public Task should_deny_enrollment(string authenticationType) => CheckDenial("billing-app", WellKnownCapabilities.EnrollFederation, authenticationType);

    [Theory]
    [MemberData(nameof(AuthenticationTypes))]
    public Task should_deny_management(string authenticationType) => CheckDenial("operator-app", WellKnownCapabilities.ManageFederation, authenticationType);

    async Task CheckDenial(string clientId, Capability capability, string authenticationType)
    {
        var token = new ClaimsPrincipal(new ClaimsIdentity([new Claim("client_id", clientId), new Claim("idtyp", "app")], authenticationType));
        var decision = await Decide(token, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Denied, AuthorizationReason.NotGranted);
    }
}
