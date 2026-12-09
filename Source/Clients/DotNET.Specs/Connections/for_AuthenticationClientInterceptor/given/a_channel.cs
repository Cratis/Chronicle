// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;

namespace Cratis.Chronicle.Connections.for_AuthenticationClientInterceptor.given;

/// <summary>
/// A real gRPC channel without TLS, as the connection creates it, in front of a server that answers every call with one empty message.
/// </summary>
public class a_channel : Specification
{
    protected static readonly TimeSpan _bound = TimeSpan.FromSeconds(10);
    protected ITokenProvider _tokenProvider;
    protected RecordingLogger<AuthenticationClientInterceptor> _logger;
    protected CallInvoker _callInvoker;
    protected Server _server;
    GrpcChannel _channel;
    int _forwardedCalls;

    protected static Method<TestRequest, TestResponse> ServerStreaming { get; } = new(
        MethodType.ServerStreaming,
        "TestService",
        "TestMethod",
        Marshallers.Create(_ => [], _ => new TestRequest()),
        Marshallers.Create(_ => [], _ => new TestResponse()));

    protected static Method<TestRequest, TestResponse> Unary { get; } = new(
        MethodType.Unary,
        "TestService",
        "TestMethod",
        Marshallers.Create(_ => [], _ => new TestRequest()),
        Marshallers.Create(_ => [], _ => new TestResponse()));

    protected int ForwardedCalls => Volatile.Read(ref _forwardedCalls);

    protected virtual TimeSpan TokenTimeout => TimeSpan.FromSeconds(10);

    void Establish()
    {
        _tokenProvider = Substitute.For<ITokenProvider>();
        _logger = new RecordingLogger<AuthenticationClientInterceptor>();
        _server = new Server();
        _channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = _server
        });
        _callInvoker = _channel
            .Intercept(headers =>
            {
                Interlocked.Increment(ref _forwardedCalls);
                return headers;
            })
            .Intercept(new AuthenticationClientInterceptor(_tokenProvider, _logger, TokenTimeout));
    }

    void Destroy() => _channel.Dispose();

    public record TestRequest;

    public record TestResponse;

    protected sealed class Server : HttpMessageHandler
    {
        readonly ConcurrentQueue<IReadOnlyList<string>> _authorization = new();

        public int Calls => _authorization.Count;

        public IReadOnlyList<string> Authorization => _authorization.LastOrDefault() ?? [];

        public IReadOnlyList<IReadOnlyList<string>> AuthorizationByCall => _authorization.ToArray();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _authorization.Enqueue(request.Headers.TryGetValues("authorization", out var values) ? [.. values] : []);

            // One length-prefixed, uncompressed, empty message.
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Version = request.Version,
                Content = new ByteArrayContent(new byte[5])
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            response.TrailingHeaders.Add("grpc-status", "0");
            return Task.FromResult(response);
        }
    }
}
