// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

/// <summary>
/// IdentityModel swallows a metadata fetch failure and validates without signing keys, so a cold outage of the
/// external authority surfaces as an invalid token whose detail names the missing signing key.
/// </summary>
public class when_the_external_authority_cannot_be_reached : given.an_external_authority
{
    string _token;

    protected override void ConfigureAuthority(JwtBearerOptions options) => options.BackchannelHttpHandler = new UnreachableAuthority();

    void Establish() => _token = CreateToken(TimeSpan.FromHours(1));
    async Task Because() => await Refuse($"Bearer {_token}");

    [Fact] void should_log_an_invalid_token_with_the_missing_signing_key() => ExpectWarning("token_invalid", nameof(SecurityTokenSignatureKeyNotFoundException));
    [Fact] void should_not_log_the_token_header_or_path() => ExpectNoRequestData(_token);

    sealed class UnreachableAuthority : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException());
    }
}
