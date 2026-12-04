// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_the_token_provider_never_answers : given.a_channel
{
    readonly TaskCompletionSource<string?> _never = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _received;

    protected override TimeSpan TokenTimeout => TimeSpan.FromMilliseconds(250);

    void Establish()
    {
        // Never completes, and is deaf to the cancellation the provider is given - the worst a provider can do.
        _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_never.Task);
    }

    async Task Because()
    {
        // Bound call creation too, so a regression cannot wedge this spec before the first read.
        using var call = await Task.Run(() => _callInvoker.AsyncServerStreamingCall(ServerStreaming, null, default, new TestRequest())).WaitAsync(_bound);
        _received = await call.ResponseStream.MoveNext(CancellationToken.None).WaitAsync(_bound);
    }

    [Fact] void should_receive_the_response() => _received.ShouldBeTrue();
    [Fact] void should_send_no_authorization_header() => _server.Authorization.ShouldBeEmpty();
    [Fact] void should_warn_about_it() => _logger.AtLevel(LogLevel.Warning).ShouldNotBeEmpty();
}
