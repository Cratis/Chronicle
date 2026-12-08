// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_calling_a_long_running_method : given.a_call_deadline_interceptor
{
    void Because()
    {
        using var call = _interceptor.AsyncUnaryCall(
            "request",
            Context(service: "Cratis.Chronicle.Contracts.Observation.Observers", method: "WaitForCompletion"),
            StartCall);
    }

    [Fact] void should_not_limit_the_wait() => _transportOptions.Deadline.ShouldBeNull();
}
