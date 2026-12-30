// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalService.when_validating;

public class and_managed_identity_is_approved : given.a_managed_identity_scenario
{
    void Establish() => Approve(true);

    async Task Because() => _result = await _scenario.Validate(Command("api://orders/.default"));

    [Fact] void should_be_valid() => _result.ShouldBeValid();
    [Fact] void should_ask_the_operator_policy_about_the_identity_scope_and_service_url() => _policy.Received().CheckManagedIdentity(new Concepts.Security.ManagedIdentityAuthorization("client", "api://orders/.default"), "https://example.com", "some-event-store");
}
