// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_an_attempt_is_hung_beyond_every_bound : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 1;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    readonly ManualResetEventSlim _release = new(false);
    readonly ManualResetEventSlim _hung = new(false);
    Task _hungAttempt;
    Exception _waitingCaller;
    Exception _callerAfterwards;

    void Establish()
    {
        _streams[_a] = Healthy;
        var channels = 0;

        // Blocking where nothing bounds it stands for whatever a real hang is stuck in.
        _onChannelCreated = () =>
        {
            if (Interlocked.Increment(ref channels) == 1)
            {
                _hung.Set();
                _release.Wait();
            }
        };
    }

    async Task Because()
    {
        _hungAttempt = Task.Run(() => _connection.Connect());
        _hung.Wait(TimeSpan.FromSeconds(10));

        // It has held the lock for longer than the connect timeout twice over plus the time the handlers are given.
        _time.Advance(TimeSpan.FromMinutes(10));
        _waitingCaller = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
        _callerAfterwards = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    void Destroy() => _release.Set();

    [Fact] void should_time_out_the_caller_that_waited_for_the_lock() => _waitingCaller.ShouldBeOfExactType<ConnectionTimedOut>();
    [Fact] void should_log_that_the_attempt_is_abandoned() => _logger.Messages.ShouldContain(_ => _.Contains("is abandoned"));
    [Fact] void should_let_the_next_caller_connect_without_waiting_for_the_hung_attempt() => _callerAfterwards.ShouldBeNull();
    [Fact] void should_be_connected_afterwards() => _isConnected.ShouldBeTrue();
}
