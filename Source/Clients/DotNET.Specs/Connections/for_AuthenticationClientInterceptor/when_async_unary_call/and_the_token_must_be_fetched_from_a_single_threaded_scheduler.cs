// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.when_async_unary_call;

/// <summary>
/// An Orleans grain turn runs on a single-threaded activation scheduler. A token fetch that has to go to the network
/// schedules its continuations on that scheduler, so blocking the same thread on the fetch can never complete.
/// </summary>
public class and_the_token_must_be_fetched_from_a_single_threaded_scheduler : given.an_authentication_client_interceptor
{
    const string Token = "fetched-token";
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource _tokenRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string?> _tokenIssued = new(TaskCreationOptions.RunContinuationsAsynchronously);
    TaskScheduler _grainScheduler;
    Metadata? _sentHeaders;
    bool _completed;

    void Establish()
    {
        _grainScheduler = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
        _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_ => FetchToken());
    }

    void Because()
    {
        var call = Task.Factory.StartNew(
            () => _interceptor.AsyncUnaryCall(new TestRequest(), CreateContext(), Continue).ResponseAsync,
            CancellationToken.None,
            TaskCreationOptions.None,
            _grainScheduler).Unwrap();

        // The token is issued only once the fetch is under way, so the fetch never completes synchronously.
        _tokenRequested.Task.Wait(_deadline);
        _tokenIssued.SetResult(Token);
        _completed = call.Wait(_deadline);
    }

    [Fact] void should_complete_the_call() => _completed.ShouldBeTrue();
    [Fact] void should_send_the_fetched_token() => _sentHeaders!.GetValue(AuthenticationClientInterceptor.AuthorizationMetadataKey).ShouldEqual($"Bearer {Token}");

    async Task<string?> FetchToken()
    {
        // Stands in for a token request that goes to the network: its continuation is scheduled on the current scheduler.
        _tokenRequested.SetResult();
        return await _tokenIssued.Task;
    }

    AsyncUnaryCall<TestResponse> Continue(TestRequest request, ClientInterceptorContext<TestRequest, TestResponse> context)
    {
        return new(
            Respond(context.Options),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
    }

    async Task<TestResponse> Respond(CallOptions options)
    {
        // Stands in for the channel, which reads the token while it starts the call - on the scheduler the call was made from.
        _sentHeaders = await HeadersSentFor(options);
        return new TestResponse();
    }

    static ClientInterceptorContext<TestRequest, TestResponse> CreateContext() =>
        new(
            new Method<TestRequest, TestResponse>(
                MethodType.Unary,
                "TestService",
                "TestMethod",
                Marshallers.Create(_ => [], _ => new TestRequest()),
                Marshallers.Create(_ => [], _ => new TestResponse())),
            "localhost",
            default);

    record TestRequest;
    record TestResponse;
}
