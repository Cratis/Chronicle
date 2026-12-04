// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authentication;

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_openiddict_rejects_the_token : given.a_refused_grpc_call
{
    void Establish()
    {
        _context.Request.Headers.Authorization = $"Bearer {Secret}";
        Authentication(AuthenticateResult.Fail("rejected", new AuthenticationProperties(new Dictionary<string, string?> { [".error_uri"] = "https://documentation.openiddict.com/errors/ID2019" })));
    }

    async Task Because() => await Challenge();

    [Fact] void should_log_the_reason() => Reason.ShouldContain("token_no_longer_valid");
    [Fact] void should_not_log_the_token_or_the_header() => (Reason.Contains(Secret) || Reason.Contains("Bearer")).ShouldBeFalse();
    [Fact] void should_still_refuse_through_the_handler() => _inner.Received(1).HandleAsync(_next, _context, Arg.Any<Microsoft.AspNetCore.Authorization.AuthorizationPolicy>(), Arg.Any<Microsoft.AspNetCore.Authorization.Policy.PolicyAuthorizationResult>());
}
