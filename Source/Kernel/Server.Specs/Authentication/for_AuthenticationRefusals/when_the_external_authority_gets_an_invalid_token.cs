// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_external_authority_gets_an_invalid_token : given.an_external_authority
{
    string _token;

    void Establish() => _token = CreateToken(TimeSpan.FromHours(1), validSignature: false);
    async Task Because() => await Refuse($"Bearer {_token}");

    [Fact] void should_log_that_the_token_is_invalid() => ExpectWarning("token_invalid");
    [Fact] void should_not_log_the_token_header_or_path() => ExpectNoRequestData(_token);
}
