// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security.for_AuthorizationDecisions;

public class when_a_trusted_proxy_user_is_named_like_a_listed_application : given.a_decision_point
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

    async Task CheckDenial(string name, Capability capability)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", name), new Claim("name", name), new Claim("preferred_username", name)],
            TrustedProxyUsers.AuthenticationType));
        var decision = await Decide(user, capability, AuthorizationScope.Kernel);
        ShouldHaveDecided(decision, AuthorizationOutcome.Denied, AuthorizationReason.NotGranted);
    }
}
