// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.ProjectionEditor.for_SaveProjectionWithInferredReadModel.when_validating;

public class and_the_caller_may_manage_but_not_read : given.a_caller_with_enforced_entitlements
{
    CommandResult _result;

    protected override Capability GrantedCapability => WellKnownCapabilities.ManageEventStore;

    async Task Because() => _result = await _scenario.Validate(_command);

    [Fact] void should_authorize_and_validate_the_command() => _result.ShouldBeSuccessful();
    [Fact] async Task should_check_the_stores_read_model_definitions() => await _readModels.Received(1).GetDefinitions();
}
