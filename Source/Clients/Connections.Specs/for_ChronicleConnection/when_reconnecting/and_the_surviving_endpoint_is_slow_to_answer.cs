// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

/// <summary>
/// The surviving server needs longer than an even share of the connect timeout to answer while the other server is
/// down. An even share alone would never let it answer, so after an attempt in which no server answered the server
/// leading the next attempt gets the whole endpoint handshake time (#6860).
/// </summary>
public class and_the_surviving_endpoint_is_slow_to_answer : given.a_connection_with_several_endpoints
{
    static readonly TimeSpan _survivorAnswersAfter = TimeSpan.FromSeconds(3);

    protected override bool WatchdogTicksQuickly => true;
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_b];

    readonly List<Subject<ConnectionKeepAlive>> _survivorSessions = [];
    int _timersBeforeReconnect;

    async Task Because()
    {
        var session = new Subject<ConnectionKeepAlive>();
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // B goes down for good; A is up, but takes longer to answer than half the connect timeout.
        ResolveTo(_a, _b);
        _streams[_b] = Observable.Never<ConnectionKeepAlive>;
        _streams[_a] = () =>
        {
            var answer = new Subject<ConnectionKeepAlive>();
            _survivorSessions.Add(answer);
            return answer;
        };
        _timersBeforeReconnect = _time.TimerDueTimes.Count;
        session.OnCompleted();
        await ReleaseWatchdogDelay();

        // First attempt: A leads with an even share and runs out of time before it answers, then B never answers.
        await StartAttemptAndWaitForHandshakeTimer();
        var next = ArmTimer();
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout) / 2);
        await next.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _time.TimerCreated = null;
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout));

        // Second attempt: B, which A failed before, leads with the whole endpoint handshake time and never answers.
        await StartAttemptAndWaitForHandshakeTimer();
        _time.TimerCreated = null;
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout));

        // Third attempt: A leads with the whole endpoint handshake time and answers in time.
        await StartAttemptAndWaitForHandshakeTimer();
        _time.TimerCreated = null;
        _time.Advance(_survivorAnswersAfter);
        _survivorSessions[^1].OnNext(new ConnectionKeepAlive());
        await WaitUntil(() => _isConnected);
    }

    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_be_connected_to_the_slow_survivor() => _connection.CurrentServerAddress.ShouldEqual(_a);
    [Fact] void should_give_the_first_server_an_even_share_on_the_first_attempt() => ReconnectTimers[0].ShouldEqual(TimeSpan.FromSeconds(ConnectTimeout) / 2);
    [Fact] void should_give_the_leading_server_the_whole_endpoint_handshake_time_after_no_server_answered() => ReconnectTimers.Count(_ => _ == TimeSpan.FromSeconds(5)).ShouldEqual(2);

    List<TimeSpan> ReconnectTimers => [.. _time.TimerDueTimes.Skip(_timersBeforeReconnect)];

    async Task StartAttemptAndWaitForHandshakeTimer()
    {
        var timer = ArmTimer();
        await ReleaseWatchdogDelay();
        await timer.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    Task ArmTimer()
    {
        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _time.TimerCreated = () => created.TrySetResult();
        return created.Task;
    }
}
