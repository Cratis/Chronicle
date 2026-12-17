// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

/// <summary>
/// An attempt in which no server answered must not make the next attempt lead with the server that failed first.
/// Otherwise a server that stays down is tried first on every attempt (#6860).
/// </summary>
public class and_every_endpoint_failed_the_previous_attempt : given.a_connection_with_several_endpoints
{
    protected override bool WatchdogTicksQuickly => true;
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_b];

    async Task Because()
    {
        var session = new Subject<ConnectionKeepAlive>();
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // Neither server answers the first reconnect attempt.
        ResolveTo(_a, _b);
        _streams[_b] = Observable.Never<ConnectionKeepAlive>;
        session.OnCompleted();
        await ReleaseWatchdogDelay();

        var firstTimer = ArmTimer();
        await ReleaseWatchdogDelay();
        await firstTimer.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        var secondTimer = ArmTimer();
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout) / 2);
        await secondTimer.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _time.TimerCreated = null;
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout));

        // The survivor answers again; the next attempt reaches it without waiting on the server that stays down.
        _streams[_b] = Healthy;
        await ReleaseWatchdogDelay();
        await WaitUntil(() => _isConnected);
    }

    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_lead_the_next_attempt_with_the_server_that_did_not_fail_first() => TriedInOrder.ShouldEqual("node-b,node-a,node-b,node-b");
    [Fact] void should_be_connected_to_the_survivor() => _connection.CurrentServerAddress.ShouldEqual(_b);

    Task ArmTimer()
    {
        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _time.TimerCreated = () => created.TrySetResult();
        return created.Task;
    }
}
