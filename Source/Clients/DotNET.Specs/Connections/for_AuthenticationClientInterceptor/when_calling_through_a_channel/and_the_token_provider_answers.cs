// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_the_token_provider_answers : given.a_channel
{
    const string Token = "issued-token";
    readonly TaskCompletionSource _tokenRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string?> _tokenResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _received;

    void Establish() => _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_ =>
    {
        _tokenRequested.SetResult();
        return _tokenResponse.Task;
    });

    async Task Because()
    {
        var options = new CallOptions(new Metadata { { "authorization", "Bearer earlier-token" } });
        var creatingCall = Task.Run(() => _callInvoker.AsyncServerStreamingCall(ServerStreaming, null, options, new TestRequest()));
        await _tokenRequested.Task.WaitAsync(_bound);
        _tokenResponse.SetResult(Token);
        using var call = await creatingCall.WaitAsync(_bound);
        _received = await call.ResponseStream.MoveNext(CancellationToken.None).WaitAsync(_bound);
    }

    [Fact] void should_receive_the_response() => _received.ShouldBeTrue();
    [Fact] void should_send_only_the_providers_bearer_token() => _server.Authorization.ShouldContainOnly($"Bearer {Token}");
}
