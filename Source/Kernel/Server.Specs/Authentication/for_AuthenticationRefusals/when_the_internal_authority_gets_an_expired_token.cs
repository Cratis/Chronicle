// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Server.Authentication.OpenIddict;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_internal_authority_gets_an_expired_token : given.an_internal_authority
{
    string _token;

    async Task Establish() => _token = await CreateToken(WellKnownAudiences.Chronicle, TimeSpan.FromMinutes(-10));
    async Task Because() => await Refuse($"Bearer {_token}");

    [Fact] void should_log_that_the_token_expired() => ExpectWarning("token_expired", "ID2019");
    [Fact] void should_not_log_the_token_header_or_path() => ExpectNoRequestData(_token);
}
