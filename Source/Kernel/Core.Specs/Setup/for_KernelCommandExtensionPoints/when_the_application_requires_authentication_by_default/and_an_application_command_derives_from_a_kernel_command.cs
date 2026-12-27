// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

public class and_an_application_command_derives_from_a_kernel_command : given.a_host_shared_with_an_application_requiring_authentication
{
    CommandResult _withoutCaller;
    int _renamesWithoutCaller;
    CommandResult _signedIn;

    async Task Because()
    {
        _withoutCaller = await Execute(new given.ApplicationRenameIdentity());
        _renamesWithoutCaller = _identities.ReceivedCalls().Count();
        using var caller = SignIn();
        _signedIn = await Execute(new given.ApplicationRenameIdentity());
    }

    [Fact] void should_refuse_the_command_without_a_caller() => _withoutCaller.IsAuthorized.ShouldBeFalse();
    [Fact] void should_not_handle_the_command_without_a_caller() => _renamesWithoutCaller.ShouldEqual(0);
    [Fact] void should_succeed_for_a_signed_in_caller() => _signedIn.IsSuccess.ShouldBeTrue();
    [Fact] void should_handle_the_command_for_a_signed_in_caller() => _identities.Received(1).Rename(IdentitySubject, "Renamed");
}
