// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_the_keep_alive_stream;

public class and_an_answer_times_out : given.a_connection_with_several_endpoints
{
    readonly TaskCompletionSource _stall = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<CancellationToken> _firstAnswerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    CancellationToken _firstAnswerToken;
    bool _canceledEarly;

    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];
    protected override TimeSpan KeepAliveAnswerTimeout => TimeSpan.FromSeconds(3);

    async Task Because()
    {
        using var session = new Subject<ConnectionKeepAlive>();
        _streams[_a] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        _keepAliveAnswer = context =>
        {
            if (_keepAlivesAnswered != 1)
            {
                return Task.CompletedTask;
            }

            var answer = _stall.Task.WaitAsync(context.CancellationToken);
            _firstAnswerStarted.TrySetResult(context.CancellationToken);
            return answer;
        };
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        var firstAnswer = await NextKeepAliveAnswer();
        _firstAnswerToken = await _firstAnswerStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        var oneTick = TimeSpan.FromTicks(1);
        _time.Advance(KeepAliveAnswerTimeout - oneTick);
        _canceledEarly = _firstAnswerToken.IsCancellationRequested;
        _time.Advance(oneTick);
        await firstAnswer.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        session.OnNext(new ConnectionKeepAlive());
        await (await NextKeepAliveAnswer()).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _stall.TrySetResult();

    [Fact] void should_not_cancel_the_answer_early() => _canceledEarly.ShouldBeFalse();
    [Fact] void should_cancel_the_answer_at_the_timeout() => _firstAnswerToken.IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_answer_the_next_keep_alive() => _keepAlivesAnswered.ShouldEqual(2);
}
