// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

public class and_a_kernel_command_declares_a_policy : given.a_host_shared_with_an_application_requiring_authentication
{
    Contracts.Commands.CommandResult _withoutCaller;
    Contracts.Commands.CommandResult _withoutTheRole;
    int _grainCallsWhenRefused;
    Contracts.Commands.CommandResult _administrator;

    async Task Because()
    {
        var command = new GrantAdministrator(new UserId(Guid.NewGuid()));
        _withoutCaller = await CommandExecutor.Execute(_pipeline, command);
        using (SignIn())
        {
            _withoutTheRole = await CommandExecutor.Execute(_pipeline, command);
        }

        _grainCallsWhenRefused = _grainFactory.ReceivedCalls().Count();
        using var caller = SignIn(AdministratorRole);
        _administrator = await CommandExecutor.Execute(_pipeline, command);
    }

    [Fact] void should_refuse_the_command_without_a_caller() => _withoutCaller.IsAuthorized.ShouldBeFalse();
    [Fact] void should_refuse_a_signed_in_caller_without_the_role() => _withoutTheRole.IsAuthorized.ShouldBeFalse();
    [Fact] void should_not_run_the_refused_commands() => _grainCallsWhenRefused.ShouldEqual(0);
    [Fact] void should_authorize_an_administrator() => _administrator.IsAuthorized.ShouldBeTrue();
    [Fact] void should_have_no_execution_exceptions_for_an_administrator() => string.Join('\n', _administrator.ExceptionMessages).ShouldEqual(string.Empty);
    [Fact] void should_succeed_for_an_administrator() => _administrator.IsSuccess.ShouldBeTrue();
}
