// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

/// <summary>
/// Of three servers, one refuses at once, one never answers and one is up but slower than an even share of the
/// connect timeout. Every server must lead an attempt with the whole endpoint handshake time before one leads again,
/// or the silent server and the refusing one take turns leading and the slow one never answers in time (#6860).
/// </summary>
public class and_a_slow_survivor_is_behind_a_failing_and_a_silent_endpoint : given.a_connection_with_several_endpoints
{
    static readonly TimeSpan _evenShare = TimeSpan.FromSeconds(2.5);
    static readonly TimeSpan _fullHandshakeTime = TimeSpan.FromSeconds(5);

    protected override bool WatchdogTicksQuickly => true;
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_b];

    readonly List<Subject<ConnectionKeepAlive>> _slowSessions = [];
    readonly List<int> _timersAtSlowSession = [];
    int _timersBeforeReconnect;

    List<TimeSpan> ReconnectTimers => [.. _time.TimerDueTimes.Skip(_timersBeforeReconnect)];

    async Task Because()
    {
        var session = new Subject<ConnectionKeepAlive>();
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // B, the server the session was on, now never answers; A refuses at once; C answers after 3 seconds.
        ResolveTo(_a, _b, _c);
        _streams[_a] = () => Observable.Throw<ConnectionKeepAlive>(Unavailable());
        _streams[_b] = Observable.Never<ConnectionKeepAlive>;
        _streams[_c] = () =>
        {
            var answer = new Subject<ConnectionKeepAlive>();
            _timersAtSlowSession.Add(_time.TimerDueTimes.Count);
            _slowSessions.Add(answer);
            return answer;
        };
        _timersBeforeReconnect = _time.TimerDueTimes.Count;
        session.OnCompleted();
        await ReleaseWatchdogDelay();

        // First attempt: A refuses, C gets an even share and runs out of time, B never answers.
        await ReleaseWatchdogDelay();
        await TimersReach(() => ReconnectTimers.Contains(_evenShare));
        _time.Advance(_evenShare);
        await TimersReach(() => ReconnectTimers.Count(_ => _ == _evenShare) >= 2);
        _time.Advance(_evenShare);

        // Second attempt: B leads with the whole endpoint handshake time and never answers.
        await ReleaseWatchdogDelay();
        await TimersReach(() => ReconnectTimers.Contains(_fullHandshakeTime));
        _time.Advance(_fullHandshakeTime);

        // Third attempt: A leads and refuses at once; C gets an even share and runs out of time, B never answers.
        await ReleaseWatchdogDelay();
        await TimersReach(() => _slowSessions.Count == 2 && _time.TimerDueTimes.Skip(_timersAtSlowSession[1]).Contains(_evenShare));
        _time.Advance(_evenShare);
        await TimersReach(() => _time.TimerDueTimes.Skip(_timersAtSlowSession[1]).Count(_ => _ == _evenShare) >= 2);
        _time.Advance(_evenShare);

        // Fourth attempt: C is the only server that has not led yet, leads with the whole time and answers.
        await ReleaseWatchdogDelay();
        await TimersReach(() => _slowSessions.Count == 3 && _time.TimerDueTimes.Skip(_timersAtSlowSession[2]).Contains(_fullHandshakeTime));
        _time.Advance(TimeSpan.FromSeconds(3));
        _slowSessions[^1].OnNext(new ConnectionKeepAlive());
        await WaitUntil(() => _isConnected);
    }

    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_be_connected_to_the_slow_survivor() => _connection.CurrentServerAddress.ShouldEqual(_c);

    async Task TimersReach(Func<bool> condition)
    {
        var deadline = TimeProvider.System.GetUtcNow() + TimeSpan.FromSeconds(10);
        while (!Holds(condition))
        {
            if (TimeProvider.System.GetUtcNow() > deadline)
            {
                throw new TimeoutException("The expected handshake timers were not created.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System);
        }
    }

    static bool Holds(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (InvalidOperationException)
        {
            // The connection added a timer while the condition read them; read again.
            return false;
        }
    }
}
