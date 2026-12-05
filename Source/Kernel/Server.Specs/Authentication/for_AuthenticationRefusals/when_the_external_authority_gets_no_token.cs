// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_external_authority_gets_no_token : given.an_external_authority
{
    async Task Because() => await Refuse();

    [Fact] void should_log_the_rpc_and_the_missing_token_reason() => ExpectWarning("token_missing", "none");
    [Fact] void should_still_run_the_configured_challenge_handler() => _chainedRan.ShouldBeTrue();
}
