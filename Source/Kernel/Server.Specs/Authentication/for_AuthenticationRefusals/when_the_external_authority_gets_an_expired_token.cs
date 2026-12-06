// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.IdentityModel.Tokens;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_external_authority_gets_an_expired_token : given.an_external_authority
{
    string _token;

    void Establish() => _token = CreateToken(TimeSpan.FromMinutes(-10));
    async Task Because() => await Refuse($"Bearer {_token}");

    [Fact] void should_log_that_the_token_expired() => ExpectWarning("token_expired", nameof(SecurityTokenExpiredException));
    [Fact] void should_not_log_the_token_header_or_path() => ExpectNoRequestData(_token);
}
