// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_the_caller_is_forbidden : given.a_refused_grpc_call
{
    void Establish() => SignIn(Email);

    async Task Because() => await Forbid();

    [Fact] void should_log_the_outcome() => Reason.ShouldContain("permission_denied");
    [Fact] void should_not_log_the_raw_subject() => Reason.Contains(Email).ShouldBeFalse();
    [Fact] void should_still_refuse_through_the_handler() => InnerCalled.ShouldBeTrue();
}
