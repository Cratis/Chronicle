// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_the_keep_alive_stream;

public class and_a_replacement_connects_while_an_answer_is_outstanding : given.a_connection_with_several_endpoints
{
    readonly TaskCompletionSource _stall = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _originalAnswer;

    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];
    protected override bool WatchdogTicksQuickly => true;

    async Task Because()
    {
        using var originalSession = new Subject<ConnectionKeepAlive>();
        var streams = 0;
        _streams[_a] = () => ++streams == 1 ? Observable.Return(new ConnectionKeepAlive()).Concat(originalSession) : Healthy();
        _keepAliveAnswer = _ => _keepAlivesAnswered == 1 ? _stall.Task : Task.CompletedTask;
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _originalAnswer = await NextKeepAliveAnswer();
        await WaitUntil(() => _keepAlivesAnswered == 1);

        originalSession.OnCompleted();
        await AdvanceWatchdogThroughFirstReconnectAttempt();
        await (await NextKeepAliveAnswer()).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _stall.TrySetResult();

    [Fact] void should_answer_the_replacement_attempt_without_waiting_for_the_original() => _keepAlivesAnswered.ShouldEqual(2);
    [Fact] void should_still_have_the_original_answer_in_flight() => _originalAnswer.IsCompleted.ShouldBeFalse();
}
