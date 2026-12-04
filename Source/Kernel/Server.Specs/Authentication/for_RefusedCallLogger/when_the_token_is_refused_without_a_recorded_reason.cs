// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_the_token_is_refused_without_a_recorded_reason : given.a_refused_grpc_call
{
    void Establish()
    {
        _context.Request.Headers.Authorization = $"Bearer {Secret}";
    }

    async Task Because() => await Challenge();

    [Fact] void should_log_the_reason() => Reason.ShouldContain("token_rejected");
    [Fact] void should_not_log_the_token_the_header_or_the_exception_text() => new[] { Secret, "Bearer", Email, "validation text" }.Any(Reason.Contains).ShouldBeFalse();
    [Fact] void should_still_refuse_through_the_handler() => InnerCalled.ShouldBeTrue();
}
