// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

/// <summary>
/// The session on the surviving server ends while the other server is down, so the server left for last is the one
/// that answers. Each server must still be tried within one connect timeout (#6860).
/// </summary>
public class and_the_surviving_endpoint_reset_its_session : given.a_connection_with_several_endpoints
{
    protected override bool WatchdogTicksQuickly => true;
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_b];

    DateTimeOffset _reconnectStarted;

    async Task Because()
    {
        var session = new Subject<ConnectionKeepAlive>();
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // The other server is down and never answers; the survivor accepts the next session.
        ResolveTo(_a, _b);
        _streams[_b] = Healthy;
        session.OnCompleted();
        await ReleaseWatchdogDelay();

        var deadEndpointTimer = ArmTimer();
        await ReleaseWatchdogDelay();
        await deadEndpointTimer.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _reconnectStarted = _time.GetUtcNow();
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout) / 2);
        await WaitUntil(() => _isConnected && _servedBy.Count == 3);
    }

    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_try_the_down_server_then_the_survivor() => TriedInOrder.ShouldEqual("node-b,node-a,node-b");
    [Fact] void should_be_connected_to_the_survivor() => _connection.CurrentServerAddress.ShouldEqual(_b);
    [Fact] void should_leave_the_survivor_time_within_the_connect_timeout() => (_time.GetUtcNow() - _reconnectStarted).ShouldBeLessThan(TimeSpan.FromSeconds(ConnectTimeout));

    Task ArmTimer()
    {
        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _time.TimerCreated = () => created.TrySetResult();
        return created.Task;
    }
}
