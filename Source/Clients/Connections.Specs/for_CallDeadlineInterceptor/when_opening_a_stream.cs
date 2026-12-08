// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_opening_a_stream : given.a_call_deadline_interceptor
{
    [Theory]
    [InlineData(MethodType.DuplexStreaming)]
    [InlineData(MethodType.ServerStreaming)]
    void should_leave_the_stream_open_ended(MethodType type)
    {
        var context = Context(type: type, service: "Cratis.Chronicle.Contracts.Observation.Observers", method: "Observe");

        if (type == MethodType.DuplexStreaming)
        {
            _interceptor.AsyncDuplexStreamingCall(context, transport =>
            {
                _transportOptions = transport.Options;
                return null!;
            });
        }
        else
        {
            _interceptor.AsyncServerStreamingCall("request", context, (_, transport) =>
            {
                _transportOptions = transport.Options;
                return null!;
            });
        }

        _transportOptions.Deadline.ShouldBeNull();
    }
}
