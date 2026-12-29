// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_calling_a_route_with_a_sign_in_credential : given.a_kernel_authentication_pipeline
{
    [Theory]
    [InlineData(ManageInfo, Caller.IdentityTicket, HttpStatusCode.Unauthorized)]
    [InlineData(ManageInfo, Caller.ExpiredIdentityTicket, HttpStatusCode.Unauthorized)]
    [InlineData(ManageInfo, Caller.AlteredIdentityTicket, HttpStatusCode.Unauthorized)]
    [InlineData(ManageInfo, Caller.Cookie, HttpStatusCode.OK)]
    [InlineData(DefaultPolicyOperation, Caller.IdentityTicket, HttpStatusCode.Unauthorized)]
    [InlineData(DefaultPolicyOperation, Caller.Cookie, HttpStatusCode.OK)]
    [InlineData(UnmappedRoute, Caller.IdentityTicket, HttpStatusCode.NotFound)]
    async Task should_return_the_expected_status(string route, Caller caller, HttpStatusCode expected)
    {
        var result = await Call(caller, route);

        result.Status.ShouldEqual(expected);
        result.HasLocation.ShouldBeFalse();
    }
}
