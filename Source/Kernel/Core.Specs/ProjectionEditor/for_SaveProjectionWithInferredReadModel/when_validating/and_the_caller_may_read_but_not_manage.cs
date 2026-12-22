// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.ProjectionEditor.for_SaveProjectionWithInferredReadModel.when_validating;

public class and_the_caller_may_read_but_not_manage : given.a_caller_with_enforced_entitlements
{
    CommandResult _result;

    protected override Capability GrantedCapability => WellKnownCapabilities.ReadEventStore;

    async Task Because() => _result = await _scenario.Validate(_command);

    [Fact] void should_deny_the_command() => _result.ShouldBeDenied();
    [Fact] async Task should_not_read_definitions() => await _readModels.DidNotReceive().GetDefinitions();
}
