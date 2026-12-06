// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

public class and_a_hung_attempt_resumes_after_it_was_replaced : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 1;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    readonly ManualResetEventSlim _release = new(false);
    readonly ManualResetEventSlim _hung = new(false);
    Task _hungAttempt;
    Exception _hungAttemptFailure;
    Exception _replacement;

    void Establish()
    {
        _streams[_a] = Healthy;
        var channels = 0;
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
        _time.Advance(TimeSpan.FromMinutes(10));
        await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
        _replacement = await Catch.Exception(() => _connection.Connect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));

        _release.Set();
        _hungAttemptFailure = await Catch.Exception(() => _hungAttempt.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    void Destroy() => _release.Set();

    [Fact] void should_connect_the_replacement() => _replacement.ShouldBeNull();
    [Fact] void should_fail_the_hung_attempt_as_one_that_can_be_retried() => _hungAttemptFailure.ShouldBeOfExactType<ConnectionTimedOut>();
    [Fact] void should_leave_the_replacement_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_have_handshaken_only_once() => _connectsPerServer[_a].ShouldEqual(1);
}
