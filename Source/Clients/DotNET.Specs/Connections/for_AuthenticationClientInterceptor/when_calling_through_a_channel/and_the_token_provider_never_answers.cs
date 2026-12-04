// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_the_token_provider_never_answers : given.a_channel
{
    readonly TaskCompletionSource<string?> _never = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception _error;

    void Establish()
    {
        // Never completes, and is deaf to the cancellation the provider is given - the worst a provider can do.
        _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_never.Task);
    }

    async Task Because()
    {
        // Starting the call returns at all only because nothing waits for the token on this thread.
        using var call = _callInvoker.AsyncServerStreamingCall(ServerStreaming, null, default, new TestRequest());
        _error = await Catch.Exception(() => call.ResponseStream.MoveNext(CancellationToken.None).WaitAsync(_bound));
    }

    [Fact] void should_fail_the_call_as_out_of_time() => ((RpcException)_error).StatusCode.ShouldEqual(StatusCode.DeadlineExceeded);
    [Fact] void should_not_reach_the_server() => _server.Calls.ShouldEqual(0);
    [Fact] void should_warn_about_it() => _logger.AtLevel(LogLevel.Warning).ShouldNotBeEmpty();
}
