// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_the_internal_authority_gets_no_token : given.an_internal_authority
{
    async Task Because() => await Refuse();

    [Fact] void should_log_the_rpc_and_the_missing_token_reason() => ExpectWarning("token_missing", "ID2000");
}
