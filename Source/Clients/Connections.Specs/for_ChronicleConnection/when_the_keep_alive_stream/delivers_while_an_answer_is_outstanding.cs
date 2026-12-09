// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_the_keep_alive_stream;

/// <summary>
/// The answer to a keep-alive shares its channel with everything else the client sends. While one is held up
/// there, the stream must still deliver the next keep-alive, or the watchdog takes a busy connection for a dead one.
/// </summary>
public class delivers_while_an_answer_is_outstanding : given.a_connection_with_several_endpoints
{
    readonly ManualResetEventSlim _channelFreed = new();
    Task _delivery;

    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    async Task Because()
    {
        using var session = new Subject<ConnectionKeepAlive>();
        _keepAliveAnswer = _ =>
        {
            // Holds the calling thread itself, as a call that cannot get onto the channel does.
            _channelFreed.Wait(TimeSpan.FromSeconds(30));
            return Task.CompletedTask;
        };
        _streams[_a] = () => Observable.Return(new ConnectionKeepAlive()).Concat(session);
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _ = await NextKeepAliveAnswer();
        await WaitUntil(() => _keepAlivesAnswered == 1);

        _delivery = Task.Run(() => session.OnNext(new ConnectionKeepAlive()));
        await _delivery.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _channelFreed.Set();

    [Fact] void should_connect() => _isConnected.ShouldBeTrue();
    [Fact] void should_take_the_next_keep_alive() => _delivery.IsCompletedSuccessfully.ShouldBeTrue();
    [Fact] void should_not_queue_another_answer() => HasPendingKeepAliveAnswer.ShouldBeFalse();
}
