// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalService.when_validating;

public class and_managed_identity_is_not_approved : given.a_managed_identity_scenario
{
    void Establish() => Approve(false, "Managed identity scope is not in ExternalServices:ManagedIdentity:AllowedScopes.");

    async Task Because() => _result = await _scenario.Validate(Command("api://orders/.default"));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
}
