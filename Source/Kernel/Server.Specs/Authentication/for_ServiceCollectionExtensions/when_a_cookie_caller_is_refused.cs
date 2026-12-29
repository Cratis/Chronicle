// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_a_cookie_caller_is_refused : given.a_kernel_authentication_pipeline
{
    [Theory]
    [InlineData(Caller.StaleCookie, HttpStatusCode.Unauthorized, "Bearer")]
    [InlineData(Caller.NonAdministratorCookie, HttpStatusCode.Forbidden, "")]
    async Task should_refuse_without_a_location_header(Caller caller, HttpStatusCode expected, string challenge)
    {
        var result = await Call(caller);

        result.Status.ShouldEqual(expected);
        result.HasLocation.ShouldBeFalse();
        result.Challenges.ShouldEqual(challenge);
    }
}
