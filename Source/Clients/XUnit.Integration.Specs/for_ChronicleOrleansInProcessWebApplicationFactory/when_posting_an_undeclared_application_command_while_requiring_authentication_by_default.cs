// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Claims;

namespace Cratis.Chronicle.XUnit.Integration.for_ChronicleOrleansInProcessWebApplicationFactory;

public class when_posting_an_undeclared_application_command_while_requiring_authentication_by_default : given.commands_served_over_http_requiring_authentication_by_default
{
    HttpStatusCode _anonymous;
    int _runsWhenAnonymous;
    HttpStatusCode _authenticated;

    async Task Because()
    {
        _anonymous = await Post(typeof(given.UndeclaredApplicationCommand), new { });
        _runsWhenAnonymous = _runs.Count;
        _authenticated = await Post(typeof(given.UndeclaredApplicationCommand), new { }, new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller")], "spec")));
    }

    [Fact] void should_refuse_the_anonymous_caller() => _anonymous.ShouldEqual(HttpStatusCode.Forbidden);
    [Fact] void should_not_run_the_command_for_the_anonymous_caller() => _runsWhenAnonymous.ShouldEqual(0);
    [Fact] void should_accept_the_authenticated_caller() => _authenticated.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_run_the_command_for_the_authenticated_caller() => _runs.Count.ShouldEqual(1);
}
