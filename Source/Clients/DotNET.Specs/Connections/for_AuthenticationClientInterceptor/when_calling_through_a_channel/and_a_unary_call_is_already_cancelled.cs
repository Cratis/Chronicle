// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_a_unary_call_is_already_cancelled : given.a_channel
{
    Exception _error;

    async Task Because()
    {
        var options = new CallOptions(cancellationToken: new CancellationToken(canceled: true));
        using var call = _callInvoker.AsyncUnaryCall(Unary, null, options, new TestRequest());
        _error = await Catch.Exception(() => call.ResponseAsync.WaitAsync(_bound));
    }

    [Fact] void should_fail_as_cancelled() => Assert.IsType<RpcException>(_error).StatusCode.ShouldEqual(StatusCode.Cancelled);
    [Fact] void should_not_forward_the_call() => ForwardedCalls.ShouldEqual(0);
    [Fact] void should_not_log_an_authentication_failure() => _logger.Entries.ShouldBeEmpty();
}
