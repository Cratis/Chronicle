// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_a_unary_call_is_disposed_while_waiting_for_a_token : given.a_channel
{
    readonly TaskCompletionSource<string?> _tokenResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;
    Status _status;
    Metadata _trailers;

    protected override TimeSpan TokenTimeout => _bound * 3;

    void Establish() => _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_tokenResponse.Task);

    async Task Because()
    {
        using var call = await Task.Run(() => _callInvoker.AsyncUnaryCall(Unary, null, default, new TestRequest())).WaitAsync(_bound);
        call.Dispose();
        _error = await Catch.Exception(() => call.ResponseAsync.WaitAsync(_bound));
        _status = call.GetStatus();
        _trailers = call.GetTrailers();
    }

    void Destroy() => _tokenResponse.TrySetResult(null);

    [Fact] void should_fail_as_cancelled() => Assert.IsType<RpcException>(_error).StatusCode.ShouldEqual(StatusCode.Cancelled);
    [Fact] void should_report_cancelled_status() => _status.StatusCode.ShouldEqual(StatusCode.Cancelled);
    [Fact] void should_have_no_trailers() => _trailers.ShouldBeEmpty();
    [Fact] void should_not_forward_the_call() => ForwardedCalls.ShouldEqual(0);
}
