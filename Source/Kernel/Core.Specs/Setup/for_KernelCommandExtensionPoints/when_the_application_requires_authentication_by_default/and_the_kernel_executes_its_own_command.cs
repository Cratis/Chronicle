// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Services;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

public class and_the_kernel_executes_its_own_command : given.a_host_shared_with_an_application_requiring_authentication
{
    Contracts.Commands.CommandResult _result;

    async Task Because() => _result = await CommandExecutor.Execute(_pipeline, new RenameIdentity(EventStore, Namespace, IdentitySubject, "Renamed"));

    [Fact] void should_authorize_the_command() => _result.IsAuthorized.ShouldBeTrue();
    [Fact] void should_have_no_execution_exceptions() => _result.ExceptionMessages.ShouldBeEmpty();
    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_handle_the_command() => _identities.Received(1).Rename(IdentitySubject, "Renamed");
}
