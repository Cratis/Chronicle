// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_an_external_token_for_the_same_client_lacks_the_application_claim : given.an_external_application_token_check
{
    async Task Because() => _outcome = await Decide(new() { ["sub"] = "subject", ["client_id"] = "operator-app", ["scp"] = "user_impersonation" });

    [Fact] void should_deny_management() => _outcome.ShouldEqual(AuthorizationOutcome.Denied);
}
