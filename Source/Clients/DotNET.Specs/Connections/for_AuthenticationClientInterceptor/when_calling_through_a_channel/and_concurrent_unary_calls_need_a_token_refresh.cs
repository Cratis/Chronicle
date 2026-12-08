// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Connections.for_OAuthTokenProvider;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_calling_through_a_channel;

public class and_concurrent_unary_calls_need_a_token_refresh : given.a_channel
{
    readonly TokenEndpoint _endpoint = new();
    OAuthTokenProvider _provider;
    int _sentWhileRefreshWasPending;

    protected override TimeSpan TokenTimeout => _bound * 3;

    async Task Establish()
    {
        var time = new ControllableTimeProvider();
        _provider = new OAuthTokenProvider(
            () => new ChronicleServerAddress("localhost"),
            "test-client",
            "test-secret",
            NullLogger<OAuthTokenProvider>.Instance,
            _endpoint,
            time);
        await _provider.GetAccessToken().WaitAsync(_bound, TimeProvider.System);
        time.Advance(TimeSpan.FromSeconds(61));
        _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(call => _provider.GetAccessToken(call.Arg<CancellationToken>()));
    }

    async Task Because()
    {
        var options = new CallOptions(new Metadata { { "authorization", "Bearer earlier-token" } });
        var creatingCalls = Task.Run(() => (
            _callInvoker.AsyncUnaryCall(Unary, null, options, new TestRequest()),
            _callInvoker.AsyncUnaryCall(Unary, null, options, new TestRequest())));

        AsyncUnaryCall<TestResponse> first;
        AsyncUnaryCall<TestResponse> second;
        try
        {
            // Releasing the refresh only after both handles are returned proves call creation did not block.
            (first, second) = await creatingCalls.WaitAsync(_bound);
            _sentWhileRefreshWasPending = ForwardedCalls;
        }
        finally
        {
            _endpoint.CompleteRefresh();
        }

        using (first)
        using (second)
        {
            await Task.WhenAll(first.ResponseAsync, second.ResponseAsync).WaitAsync(_bound);
        }
    }

    void Destroy() => _provider.Dispose();

    [Fact] void should_not_send_either_call_while_the_token_is_pending() => _sentWhileRefreshWasPending.ShouldEqual(0);
    [Fact] void should_make_only_one_additional_request_to_the_token_endpoint() => _endpoint.Requests.ShouldEqual(2);

    [Fact]
    void should_send_both_calls_with_only_the_refreshed_bearer_token()
    {
        _server.Calls.ShouldEqual(2);
        Assert.All(_server.AuthorizationByCall, headers => headers.ShouldContainOnly("Bearer refreshed-value"));
    }

    sealed class TokenEndpoint : HttpMessageHandler
    {
        readonly TaskCompletionSource _refresh = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int _requests;

        public int Requests => Volatile.Read(ref _requests);

        public void CompleteRefresh() => _refresh.SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var initialRequest = Interlocked.Increment(ref _requests) == 1;
            if (!initialRequest)
            {
                await _refresh.Task.WaitAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(initialRequest
                    ? """{"access_token":"expired-value","expires_in":60}"""
                    : """{"access_token":"refreshed-value","expires_in":3600}""")
            };
        }
    }
}
