// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals.given;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_the_kernel_authenticates_http_callers : given.a_kernel_authentication_pipeline
{
    const string MissingBearer = "Bearer";
    const string InvalidBearer = "Bearer error=\"invalid_token\", error_description=\"The specified token is invalid.\", error_uri=\"https://documentation.openiddict.com/errors/ID2004\"";
    const string ExpiredBearer = "Bearer error=\"invalid_token\", error_description=\"The specified token is no longer valid.\", error_uri=\"https://documentation.openiddict.com/errors/ID2019\"";
    const string InsufficientAccess = "Bearer error=\"insufficient_access\", error_description=\"The user represented by the token is not allowed to perform the requested action.\", error_uri=\"https://documentation.openiddict.com/errors/ID2095\"";
    const string ForeignIssuer = "Bearer error=\"invalid_token\", error_description=\"The issuer 'https://foreign.example' is invalid\"";

    [Theory]
    [InlineData(Caller.Anonymous, HttpStatusCode.Unauthorized, MissingBearer)]
    [InlineData(Caller.GarbageBearer, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.ExpiredAccessToken, HttpStatusCode.Unauthorized, ExpiredBearer)]
    [InlineData(Caller.AlteredAccessToken, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.ExpiredIdentityTicket, HttpStatusCode.Unauthorized, MissingBearer)]
    [InlineData(Caller.AlteredIdentityTicket, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.TruncatedIdentityTicket, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.LongBearer, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.ForeignIdentityTicket, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.IdentityRefreshToken, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.IdentityTicketWithFaultedPolicyLookup, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.IdentityTicketWithUnfinishedPolicyLookup, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.NonAdministratorIdentityTicket, HttpStatusCode.Forbidden, "")]
    [InlineData(Caller.StaleCookie, HttpStatusCode.Unauthorized, null)]
    [InlineData(Caller.CookieWithBadBearer, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.NonAdministratorCookie, HttpStatusCode.Forbidden, null)]
    [InlineData(Caller.NonAdministratorToken, HttpStatusCode.Forbidden, InsufficientAccess)]
    [InlineData(Caller.ForeignJwt, HttpStatusCode.Unauthorized, ForeignIssuer)]
    [InlineData(Caller.ProxyWithBadBearer, HttpStatusCode.Unauthorized, InvalidBearer)]
    [InlineData(Caller.ProxyWithLeftoverCookie, HttpStatusCode.Unauthorized, MissingBearer)]
    [InlineData(Caller.UnverifiedProxy, HttpStatusCode.Unauthorized, MissingBearer)]
    async Task should_refuse_the_caller(Caller caller, HttpStatusCode status, string? challenges)
    {
        var result = await Call(caller);

        result.Status.ShouldEqual(status);
        result.OperationRan.ShouldBeFalse();
        if (challenges is not null)
        {
            result.HasLocation.ShouldBeFalse();
            result.Challenges.ShouldEqual(challenges);
        }
    }

    [Theory]
    [InlineData(Caller.JwtAccessToken, UserId)]
    [InlineData(Caller.AccessToken, UserId)]
    [InlineData(Caller.IdentityTicket, UserId)]
    [InlineData(Caller.Cookie, UserId)]
    [InlineData(Caller.ExternalJwt, an_external_authority.ExternalSubject)]
    [InlineData(Caller.ExternalIdentityTicket, UserId)]
    [InlineData(Caller.Proxy, ProxyUser)]
    async Task should_run_the_operation_as_the_caller(Caller caller, string subject)
    {
        var result = await Call(caller);

        result.Status.ShouldEqual(HttpStatusCode.OK);
        result.Subject.ShouldEqual(subject);
    }
}
