// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Chronicle.Identities;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.when_the_application_requires_authentication_by_default;

/// <summary>
/// Arc finds a handler by the exact command type and discovers only the open definition, so the closed command never
/// reaches a handler. The evaluator the pipeline authorizes with is asked directly instead.
/// </summary>
public class and_the_evaluator_is_asked_about_a_command_closed_over_a_kernel_type : given.a_host_shared_with_an_application_requiring_authentication
{
    bool _withoutCaller;
    bool _signedIn;

    void Because()
    {
        var evaluator = _provider.GetRequiredService<IAuthorizationEvaluator>();
        _withoutCaller = evaluator.IsAuthorized(typeof(given.ApplicationEnvelope<RenameIdentity>));
        using var caller = SignIn();
        _signedIn = evaluator.IsAuthorized(typeof(given.ApplicationEnvelope<RenameIdentity>));
    }

    [Fact] void should_refuse_the_command_without_a_caller() => _withoutCaller.ShouldBeFalse();
    [Fact] void should_authorize_the_command_for_a_signed_in_caller() => _signedIn.ShouldBeTrue();
}
