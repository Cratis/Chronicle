// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_the_caller_set_a_deadline : given.a_call_deadline_interceptor
{
    [Theory]
    [InlineData(15)]
    [InlineData(120)]
    [InlineData(null)]
    void should_keep_the_callers_deadline(int? seconds)
    {
        var deadline = seconds is { } value ? _time.GetUtcNow().UtcDateTime.AddSeconds(value) : DateTime.MaxValue;

        using var call = _interceptor.AsyncUnaryCall("request", Context(new CallOptions(deadline: deadline)), StartCall);

        _transportOptions.Deadline.ShouldEqual(deadline);
    }
}
