// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_CallDeadlineInterceptor;

public class when_the_call_expires : given.a_call_deadline_interceptor
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_deadline_expiry_for_the_unary_call(bool blocking)
    {
        var deadline = _time.GetUtcNow().UtcDateTime.AddSeconds(10);
        var context = Context(new CallOptions(deadline: deadline));
        var failure = new RpcException(new Status(StatusCode.DeadlineExceeded, string.Empty), new Metadata { { "test-trailer", "present" } });

        var error = await Catch.Exception(async () =>
        {
            if (blocking)
            {
                _interceptor.BlockingUnaryCall("request", context, (_, _) => throw failure);
            }
            else
            {
                using var call = _interceptor.AsyncUnaryCall("request", context, (_, _) => Response(Task.FromException<string>(failure)));
                await call.ResponseAsync;
            }
        });

        error.ShouldBeOfExactType<CallDeadlineExceeded>();
        var expiry = (CallDeadlineExceeded)error;
        expiry.StatusCode.ShouldEqual(StatusCode.DeadlineExceeded);
        expiry.Method.ShouldEqual(context.Method.FullName);
        expiry.Deadline.ShouldEqual(deadline);
        expiry.Trailers.GetValue("test-trailer").ShouldEqual("present");
    }
}
