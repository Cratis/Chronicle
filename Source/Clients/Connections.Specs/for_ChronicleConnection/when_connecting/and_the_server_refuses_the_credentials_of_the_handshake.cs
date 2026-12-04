// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Clients;
using Grpc.Core;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

/// <summary>
/// The kernel refuses the keep-alive stream's credentials. The authentication interceptor only retries unary calls,
/// so every later attempt was made with the same token and the same connection identifier (#6550).
/// </summary>
public class and_the_server_refuses_the_credentials_of_the_handshake : given.a_connection_with_several_endpoints
{
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];
    protected override ITokenProvider? TokenProvider => _tokenProvider;

    readonly ITokenProvider _tokenProvider = Substitute.For<ITokenProvider>();
    readonly TaskCompletionSource _refreshed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _tokenProvider.Refresh(Arg.Any<CancellationToken>()).Returns(_ =>
    {
        _refreshed.TrySetResult();
        return Task.FromResult<string?>(null);
    });

    async Task Because()
    {
        _streams[_a] = () => Observable.Throw<ConnectionKeepAlive>(new RpcException(new Status(StatusCode.Unauthenticated, "token expired")));
        await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));

        // The refresh runs in the background so it cannot hold up trying the next server.
        await Catch.Exception(() => _refreshed.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    [Fact] void should_refresh_the_access_token() => _tokenProvider.Received(1).Refresh(Arg.Any<CancellationToken>());
    [Fact] void should_renew_the_connection_identifier() => _lifecycle.Received(1).RenewConnectionId();
}
