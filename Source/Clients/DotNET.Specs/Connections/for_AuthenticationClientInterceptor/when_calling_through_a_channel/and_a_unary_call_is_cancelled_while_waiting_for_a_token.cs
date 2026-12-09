// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_a_unary_call_is_cancelled_while_waiting_for_a_token : given.a_channel
{
    readonly TaskCompletionSource<string?> _tokenResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;

    protected override TimeSpan TokenTimeout => _bound * 3;

    void Establish() => _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_tokenResponse.Task);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var options = new CallOptions(cancellationToken: cancellation.Token);
        using var call = await Task.Run(() => _callInvoker.AsyncUnaryCall(Unary, null, options, new TestRequest())).WaitAsync(_bound);
        await cancellation.CancelAsync();
        _error = await Catch.Exception(() => call.ResponseAsync.WaitAsync(_bound));
    }

    void Destroy() => _tokenResponse.TrySetResult(null);

    [Fact] void should_fail_as_cancelled() => Assert.IsType<RpcException>(_error).StatusCode.ShouldEqual(StatusCode.Cancelled);
    [Fact] void should_not_forward_the_call() => ForwardedCalls.ShouldEqual(0);
}
