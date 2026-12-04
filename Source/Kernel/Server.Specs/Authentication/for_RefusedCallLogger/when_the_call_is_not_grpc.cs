// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authentication;

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_the_call_is_not_grpc : given.a_refused_grpc_call
{
    void Establish()
    {
        _context.Request.ContentType = "application/json";
        Authentication(AuthenticateResult.NoResult());
    }

    async Task Because() => await Challenge();

    [Fact] void should_not_log() => _logger.Messages.ShouldBeEmpty();
    [Fact] void should_still_refuse_through_the_handler() => _inner.Received(1).HandleAsync(_next, _context, Arg.Any<Microsoft.AspNetCore.Authorization.AuthorizationPolicy>(), Arg.Any<Microsoft.AspNetCore.Authorization.Policy.PolicyAuthorizationResult>());
}
