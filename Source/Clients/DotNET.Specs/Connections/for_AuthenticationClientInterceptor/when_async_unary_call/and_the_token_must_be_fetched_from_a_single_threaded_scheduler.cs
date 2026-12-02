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
        _completed = call.Wait(_deadline);
    }

    [Fact] void should_complete_the_call() => _completed.ShouldBeTrue();
    [Fact] void should_send_the_fetched_token() => _sentHeaders!.GetValue(AuthenticationClientInterceptor.AuthorizationMetadataKey).ShouldEqual($"Bearer {Token}");

    static async Task<string?> FetchToken()
    {
        // Stands in for a token request that does not complete synchronously: its continuation goes to the current scheduler.
        await Task.Yield();
        return Token;
    }

    AsyncUnaryCall<TestResponse> Continue(TestRequest request, ClientInterceptorContext<TestRequest, TestResponse> context)
    {
        _sentHeaders = context.Options.Headers;
        return new(
            Task.FromResult(new TestResponse()),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { });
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
