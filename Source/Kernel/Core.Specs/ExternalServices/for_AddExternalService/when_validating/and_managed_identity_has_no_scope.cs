// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalService.when_validating;

public class and_managed_identity_has_no_scope : given.a_managed_identity_scenario
{
    void Establish() => Approve(true);

    async Task Because() => _result = await _scenario.Validate(Command(string.Empty));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
}
