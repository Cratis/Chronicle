// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

/// <summary>
/// Of three servers, two never answer and one is up but needs four seconds to answer. The silent servers each take
/// their turn leading an attempt with the whole endpoint handshake time, and then the slow server leads and answers,
/// instead of the silent ones using the time up ahead of it on every attempt (#6860).
/// </summary>
public class and_a_slow_survivor_is_behind_two_silent_endpoints : given.a_connection_with_several_endpoints
{
    static readonly TimeSpan _fullHandshakeTime = TimeSpan.FromSeconds(5);

    protected override bool WatchdogTicksQuickly => true;
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_b];

    readonly List<Subject<ConnectionKeepAlive>> _slowSessions = [];
    readonly List<int> _timersAtSlowSession = [];
    int _timersSeen;

    async Task Because()
    {
        var session = new Subject<ConnectionKeepAlive>();
        _streams[_b] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // B, the server the session was on, and A never answer; C answers after 4 seconds.
        ResolveTo(_a, _b, _c);
        _streams[_a] = Observable.Never<ConnectionKeepAlive>;
        _streams[_b] = Observable.Never<ConnectionKeepAlive>;
        _streams[_c] = () =>
        {
            var answer = new Subject<ConnectionKeepAlive>();
            _timersAtSlowSession.Add(_time.TimerDueTimes.Count);
            _slowSessions.Add(answer);
            return answer;
        };
        _timersSeen = _time.TimerDueTimes.Count;
        session.OnCompleted();
        await ReleaseWatchdogDelay();

        // First attempt: every server gets an even share, and none answers in it.
        await ReleaseWatchdogDelay();
        await AdvanceByNextTimer();
        await AdvanceByNextTimer();
        await AdvanceByNextTimer();

        // Second and third attempts: the silent servers lead in turn with the whole endpoint handshake time.
        await ReleaseWatchdogDelay();
        await AdvanceByNextTimer();
        await ReleaseWatchdogDelay();
        await AdvanceByNextTimer();

        // Fourth attempt: C, the only server that has not led yet, leads with the whole time and answers.
        await ReleaseWatchdogDelay();
        await TimersReach(() => _slowSessions.Count == 2 && _time.TimerDueTimes.Skip(_timersAtSlowSession[1]).Contains(_fullHandshakeTime));
        _time.Advance(TimeSpan.FromSeconds(4));
        _slowSessions[^1].OnNext(new ConnectionKeepAlive());
        await WaitUntil(() => _isConnected);
    }

    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_be_connected_to_the_slow_survivor() => _connection.CurrentServerAddress.ShouldEqual(_c);

    async Task AdvanceByNextTimer()
    {
        await TimersReach(() => _time.TimerDueTimes.Count > _timersSeen);
        var due = _time.TimerDueTimes[_timersSeen];
        _timersSeen++;
        _time.Advance(due);
    }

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
