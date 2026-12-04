// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Clients;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_the_token_provider_never_answers : given.a_connection_with_several_endpoints
{
    static readonly Method<object, object> _connect = new(
        MethodType.ServerStreaming,
        "TestService",
        "Connect",
        Marshallers.Create<object>(_ => [], _ => new()),
        Marshallers.Create<object>(_ => [], _ => new()));

    readonly TaskCompletionSource<string?> _never = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ITokenProvider _tokenProvider;

    protected override int ConnectTimeout => 1;

    protected override ITokenProvider? TokenProvider
    {
        get
        {
            if (_tokenProvider is null)
            {
                // Never completes, and is deaf to the cancellation it is given - the worst a provider can do.
                _tokenProvider = Substitute.For<ITokenProvider>();
                _tokenProvider.GetAccessToken(Arg.Any<CancellationToken>()).Returns(_never.Task);
            }

            return _tokenProvider;
        }
    }

    protected override ICorrelationIdAccessor CorrelationIdAccessor
    {
        get
        {
            // A real call is made through the connection's interceptors, which read the correlation id.
            var accessor = Substitute.For<ICorrelationIdAccessor>();
            accessor.Current.Returns(CorrelationId.New());
            return accessor;
        }
    }

    async Task Because()
    {
        // The handshake against node-a is a real call through the connection's own channel and authentication, so it
        // is the token provider it waits for. The manual clock never moves: only the bound on the token ends the attempt.
        _streams[_a] = () => Observable.FromAsync(cancellationToken => Handshake(_callInvokers[^1], cancellationToken));
        _streams[_b] = Healthy;

        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(20), TimeProvider.System);
    }

    [Fact] void should_move_on_to_the_next_endpoint() => _connection.CurrentServerAddress.ShouldEqual(_b);
    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_report_that_the_attempt_ran_out_of_time() => _logger.Messages.ShouldContain(_ => _.Contains("node-a:35000") && _.Contains(nameof(StatusCode.DeadlineExceeded)));

    static async Task<ConnectionKeepAlive> Handshake(CallInvoker callInvoker, CancellationToken cancellationToken)
    {
        using var call = callInvoker.AsyncServerStreamingCall(_connect, null, new CallOptions(cancellationToken: cancellationToken), new());
        await call.ResponseStream.MoveNext(cancellationToken);
        return new ConnectionKeepAlive { ConnectionId = "connection" };
    }
}
