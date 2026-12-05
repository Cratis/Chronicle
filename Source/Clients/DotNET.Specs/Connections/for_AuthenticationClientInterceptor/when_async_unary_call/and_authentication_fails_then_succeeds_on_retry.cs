// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_async_unary_call;

public class and_authentication_fails_then_succeeds_on_retry : given.an_authentication_client_interceptor
{
    const string Token = "initial-token";
    const string RefreshedToken = "refreshed-token";
    readonly List<string[]> _authorizationHeaders = [];
    string _response;
    string _currentToken = Token;
    TestRequest _request;
    ClientInterceptorContext<TestRequest, TestResponse> _context;
    Interceptor.AsyncUnaryCallContinuation<TestRequest, TestResponse> _continuation;
    TaskCompletionSource<TestResponse> _firstResponseSource;
    TaskCompletionSource<TestResponse> _retryResponseSource;

    void Establish()
    {
        _request = new TestRequest();
        _context = CreateContext();
        _firstResponseSource = new TaskCompletionSource<TestResponse>();
        _retryResponseSource = new TaskCompletionSource<TestResponse>();

        _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_ => _currentToken);
        _tokenProvider.Refresh(Arg.Any<CancellationToken>()).Returns(_ => _currentToken = RefreshedToken);

        _continuation = (req, ctx) =>
        {
            _authorizationHeaders.Add(ctx.Options.Headers!.Where(entry => entry.Key == "authorization").Select(entry => entry.Value).ToArray());
            if (_authorizationHeaders.Count == 1)
            {
                _firstResponseSource.SetException(new RpcException(new Status(StatusCode.Unauthenticated, "Token expired")));
                return CreateAsyncUnaryCall(_firstResponseSource.Task);
            }

            _retryResponseSource.SetResult(new TestResponse { Message = "Success" });
            return CreateAsyncUnaryCall(_retryResponseSource.Task);
        };
    }

    async Task Because()
    {
        using var result = _interceptor.AsyncUnaryCall(_request, _context, _continuation);
        _response = (await result.ResponseAsync.WaitAsync(TimeSpan.FromSeconds(10))).Message;
    }

    [Fact] void should_send_only_the_initial_bearer_on_the_first_call() => _authorizationHeaders[0].ShouldContainOnly($"Bearer {Token}");
    [Fact] void should_send_only_the_refreshed_bearer_on_retry() => _authorizationHeaders[1].ShouldContainOnly($"Bearer {RefreshedToken}");
    [Fact] void should_return_successful_response() => _response.ShouldEqual("Success");

    ClientInterceptorContext<TestRequest, TestResponse> CreateContext()
    {
        var method = new Method<TestRequest, TestResponse>(
            MethodType.Unary,
            "TestService",
            "TestMethod",
            Marshallers.Create(_ => [], _ => new TestRequest()),
            Marshallers.Create(_ => [], _ => new TestResponse()));

        return new ClientInterceptorContext<TestRequest, TestResponse>(
            method,
            "localhost",
            default);
    }

    AsyncUnaryCall<TestResponse> CreateAsyncUnaryCall(Task<TestResponse> responseTask) =>
        new(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });

    record TestRequest;
    record TestResponse
    {
        public string Message { get; init; } = string.Empty;
    }
}
