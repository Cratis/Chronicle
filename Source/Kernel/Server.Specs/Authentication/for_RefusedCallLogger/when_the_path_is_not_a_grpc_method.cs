// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_the_path_is_not_a_grpc_method : given.a_refused_grpc_call
{
    void Establish() => _context.Request.Path = "/some/secret-path/with?token=x";

    async Task Because() => await Challenge();

    [Fact] void should_log_an_unknown_rpc() => Reason.ShouldContain("Refused unknown as");
    [Fact] void should_not_log_the_raw_path() => Reason.Contains("secret-path").ShouldBeFalse();
}
