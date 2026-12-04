// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger;

public class when_logging_throws : given.a_refused_grpc_call
{
    void Establish() => _logger.Throw = true;

    async Task Because() => await Challenge();

    [Fact] void should_still_delegate_to_the_handler() => InnerCalled.ShouldBeTrue();
}
