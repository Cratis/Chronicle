// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

public class after_two_consecutive_server_losses : given.a_connection_with_several_endpoints
{
    protected override bool WatchdogTicksQuickly => true;
    protected override bool RotateIdOnDisconnect => true;

    ChronicleServerAddress _afterFirstLoss;
    bool _deliveredTeardownError;
    (int Disconnects, int Attempts, bool IsConnected) _afterQuietPoll;

    async Task Because()
    {
        var firstSession = new UndisposableStream();
        _streams[_a] = () => firstSession;
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await WaitUntil(() => _keepAlivesAnswered == 1);

        var secondSession = new Subject<ConnectionKeepAlive>();
        ResolveTo(_b);
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(secondSession);
        _handlers[0].OnDispose = () =>
        {
            firstSession.Observer!.OnError(Unavailable());
            _deliveredTeardownError = true;
        };

        // Keep A live until the watchdog acts on the coalesced report. A ends during transport disposal.
        var firstId = _lifecycle.ConnectionId;
        _connection.ReportSessionLost(firstId);
        _connection.ReportSessionLost(firstId);
        await AdvanceWatchdogThroughFirstReconnectAttempt();
        _afterFirstLoss = _connection.CurrentServerAddress;
        await WaitUntil(() => _keepAlivesAnswered == 2);

        // B is healthy and time has not advanced. Let the watchdog complete a poll before losing B.
        await TickWatchdog();
        _afterQuietPoll = (_disconnectedCalls, _servedBy.Count, _isConnected);

        ResolveTo(_c);
        _streams[_c] = Healthy;
        secondSession.OnError(Unavailable());
        await AdvanceWatchdogThroughFirstReconnectAttempt();
        await WaitUntil(() => _keepAlivesAnswered == 3);
    }

    [Fact] void should_receive_the_old_stream_error_during_teardown() => _deliveredTeardownError.ShouldBeTrue();
    [Fact] void should_keep_the_first_replacement_live_until_its_own_loss() => _afterQuietPoll.ShouldEqual((1, 2, true));
    [Fact] void should_recover_both_times_on_the_same_connection() => _isConnected.ShouldBeTrue();
    [Fact] void should_have_recovered_against_the_first_replacement() => _afterFirstLoss.ShouldEqual(_b);
    [Fact] void should_recover_against_the_second_replacement() => _connection.CurrentServerAddress.ShouldEqual(_c);
    [Fact] void should_resolve_the_candidates_for_every_attempt() => _resolver.Received(3).Resolve(Arg.Any<ChronicleConnectionString>());
    [Fact] void should_try_each_endpoint_once_in_order() => _servedBy.ShouldEqual([_a, _b, _c]);
    [Fact] void should_create_a_new_call_invoker_for_every_attempt() => _callInvokers.Distinct().Count().ShouldEqual(3);
    [Fact] void should_create_a_new_transport_for_every_attempt() => _handlers.Distinct().Count().ShouldEqual(3);
    [Fact] void should_dispose_the_transports_it_replaced() => _handlers.Take(2).All(_ => _.IsDisposed).ShouldBeTrue();
    [Fact] void should_keep_the_current_transport() => _handlers[2].IsDisposed.ShouldBeFalse();
    [Fact] void should_report_each_loss_once() => _disconnectedCalls.ShouldEqual(2);

    class UndisposableStream : IObservable<ConnectionKeepAlive>
    {
        public IObserver<ConnectionKeepAlive>? Observer { get; private set; }

        public IDisposable Subscribe(IObserver<ConnectionKeepAlive> observer)
        {
            Observer = observer;
            observer.OnNext(new ConnectionKeepAlive());
            return Disposable.Empty;
        }
    }
}
