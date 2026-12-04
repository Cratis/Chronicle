// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.for_ConnectionLifecycle;

/// <summary>
/// A failed dial renews the identifier while the disconnected handlers are still tearing down the session under the
/// old one. The identifier must stay put until they are done (#6550).
/// </summary>
public class when_renewing_the_identifier_while_disconnecting : Specification
{
    readonly TaskCompletionSource _handlerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseHandler = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ConnectionLifecycle _lifecycle;
    ConnectionId _beforeDisconnecting;
    ConnectionId _whileDisconnecting;
    ConnectionId _afterDisconnecting;
    ConnectionId _renewedAfterwards;

    void Establish()
    {
        _lifecycle = new ConnectionLifecycle(NullLogger<ConnectionLifecycle>.Instance);
        _lifecycle.OnDisconnected += async () =>
        {
            _handlerStarted.SetResult();
            await _releaseHandler.Task;
        };
    }

    async Task Because()
    {
        await _lifecycle.Connected();
        _beforeDisconnecting = _lifecycle.ConnectionId;
        var disconnecting = _lifecycle.Disconnected();
        await _handlerStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        _lifecycle.RenewConnectionId();
        _whileDisconnecting = _lifecycle.ConnectionId;

        _releaseHandler.SetResult();
        await disconnecting.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _afterDisconnecting = _lifecycle.ConnectionId;

        _lifecycle.RenewConnectionId();
        _renewedAfterwards = _lifecycle.ConnectionId;
    }

    [Fact] void should_keep_the_identifier_while_the_handlers_run() => _whileDisconnecting.ShouldEqual(_beforeDisconnecting);
    [Fact] void should_renew_it_once_they_are_done() => _afterDisconnecting.ShouldNotEqual(_beforeDisconnecting);
    [Fact] void should_renew_it_on_request_when_disconnected() => _renewedAfterwards.ShouldNotEqual(_afterDisconnecting);
}
