// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_the_default_is_disabled : given.a_call_deadline_interceptor
{
    void Establish() => _interceptor = new(Timeout.InfiniteTimeSpan, _time);

    void Because()
    {
        using var call = _interceptor.AsyncUnaryCall("request", Context(), StartCall);
    }

    [Fact] void should_not_set_a_deadline() => _transportOptions.Deadline.ShouldBeNull();
}
